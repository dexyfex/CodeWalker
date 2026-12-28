#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeWalker.Properties;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace CodeWalker.Utils;

/// <summary>
/// Offers new GitHub releases at startup. Only does something when CodeWalker was installed with the Setup.exe:
/// copies from the zip, and development builds, don't check for updates.
/// </summary>
public static class UpdateChecker
{
    private const string RepositoryUrl = "https://github.com/niekschoemaker/CodeWalker";

    private const string AfterQuitUpdateArgument = "--after-quit-update";

    private enum Choice { NotNow, OnQuit, Restart }

    /// <summary>The downloaded update to install and restart with, once the main form has closed.</summary>
    private static VelopackAsset? pendingUpdate;
    private static UpdateManager? manager;
    private static bool windowsIsShuttingDown;

    /// <summary>
    /// Holds the version that the user agreed to install when quitting. It's a file, as another CodeWalker program
    /// can be the last one to close, or the download can still have to finish the next time.
    /// It's in the folder that updates leave alone, and that uninstalling removes.
    /// </summary>
    private static string QuitUpdateFile => Path.Combine(AppContext.BaseDirectory, "..", "update-on-quit.txt");

    /// <summary>True when installed with the Setup.exe, which is when updates are possible.</summary>
    public static bool IsInstalled { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, "sq.version"));

    /// <summary>Whether to install every update when quitting, without asking.</summary>
    public static bool UpdateOnQuit
    {
        get => Settings.Default.UpdateOnQuit;
        set
        {
            Settings.Default.UpdateOnQuit = value;
            Settings.Default.Save();
            if (!value && IsInstalled) SetQuitUpdate(null);
        }
    }

    /// <summary>Checks for an update in the background, once <paramref name="mainForm"/> is on screen.</summary>
    public static void CheckWhenShown(Form mainForm)
    {
        if (!IsInstalled) return;
        mainForm.FormClosed += (_, e) => windowsIsShuttingDown = e.CloseReason == CloseReason.WindowsShutDown;
        mainForm.Shown += async (_, _) =>
        {
            try
            {
                await CheckAsync(mainForm);
            }
            catch (Exception ex)
            {
                // e.g. no internet connection; not worth bothering the user with
                Trace.TraceWarning("Checking for updates failed: " + ex);
            }
        };
    }

    private static async Task CheckAsync(Form mainForm)
    {
        manager = CreateManager();
        if (manager is not { IsInstalled: true }) return;

        var update = await Task.Run(manager.CheckForUpdatesAsync);
        if (update == null || mainForm.IsDisposed) return;

        var version = update.TargetFullRelease.Version.ToString();
        var choice = UpdateOnQuit || GetQuitUpdate() == version ? Choice.OnQuit : ShowUpdateDialog(mainForm, manager, update);
        if (choice == Choice.OnQuit)
        {
            // When this doesn't finish before quitting, the next start continues with it.
            SetQuitUpdate(version);
            await Task.Run(() => manager.DownloadUpdatesAsync(update));
            return;
        }
        if (choice != Choice.Restart || !WaitForOtherProcesses(mainForm)) return;

        // Close everything the normal way, so windows with unsaved changes can still ask about them.
        pendingUpdate = update.TargetFullRelease;
        if (!CloseAllForms(mainForm))
        {
            pendingUpdate = null;
        }
    }

    /// <summary>
    /// Installs the update the user agreed to, if any. Has to be called last, after the main form has closed.
    /// Doesn't return when the same program has to start again, with the same arguments.
    /// </summary>
    public static void ApplyPendingUpdate(string[] args)
    {
        if (!IsInstalled) return;
        try
        {
            if (pendingUpdate == null || manager == null)
            {
                ApplyQuitUpdate();
                return;
            }
            SetQuitUpdate(null);
            manager.ApplyUpdatesAndRestart(pendingUpdate, InstalledPrograms.GetRestartArguments(args));
        }
        catch (Exception ex)
        {
            Trace.TraceError("Installing the update failed: " + ex);
            MessageBox.Show("The update could not be installed.\n" + ex.Message, "CodeWalker update", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void ApplyQuitUpdate()
    {
        // Windows would stop the updater halfway.
        if (windowsIsShuttingDown || GetQuitUpdate() is not { } version) return;

        manager ??= CreateManager();
        if (manager.UpdatePendingRestart is not { } update || update.Version.ToString() != version) return;

        // Updating stops all programs, so leave it to the last one that closes.
        if (GetOtherProcesses().Count > 0) return;

        // Only try once: if it fails, the next start asks again.
        SetQuitUpdate(null);

        // The updater changes the shortcuts last. Restarting is the only way to run something after that.
        manager.WaitExitThenApplyUpdates(update, silent: false, restart: true, [AfterQuitUpdateArgument]);
    }

    /// <summary>
    /// True if CodeWalker.exe was only started to finish an update that was installed when quitting. Velopack's
    /// OnRestarted hook has done that by then, so it should exit without showing anything.
    /// </summary>
    internal static bool IsAfterQuitUpdate(string[] args) => args is [AfterQuitUpdateArgument];

    private static string? GetQuitUpdate() => File.Exists(QuitUpdateFile) ? File.ReadAllText(QuitUpdateFile).Trim() : null;

    private static void SetQuitUpdate(string? version)
    {
        if (version == null) File.Delete(QuitUpdateFile);
        else File.WriteAllText(QuitUpdateFile, version);
    }

    private static UpdateManager CreateManager()
    {
        // Only CodeWalker.exe runs VelopackApp, which sets the locator. The other programs have to create it.
        var locator = VelopackLocator.IsCurrentSet ? VelopackLocator.Current : VelopackLocator.CreateDefaultForPlatform();

        // Pre-releases are only offered to people who already run one.
        var isPrerelease = locator.CurrentlyInstalledVersion is { IsPrerelease: true };
        return new UpdateManager(new GithubSource(RepositoryUrl, null, isPrerelease), null, locator);
    }

    /// <summary>Asks whether to update. With <see cref="Choice.Restart"/>, the update is downloaded by then.</summary>
    private static Choice ShowUpdateDialog(Form owner, UpdateManager manager, UpdateInfo update)
    {
        using var cancellation = new CancellationTokenSource();
        var downloaded = false;

        var progressBar = new TaskDialogProgressBar();
        var downloadPage = new TaskDialogPage
        {
            Caption = "CodeWalker update",
            Heading = $"Downloading CodeWalker {update.TargetFullRelease.Version}...",
            ProgressBar = progressBar,
            Buttons = { TaskDialogButton.Cancel },
        };
        downloadPage.Created += async (_, _) =>
        {
            try
            {
                var progress = new Progress<int>(percent =>
                {
                    if (downloadPage.BoundDialog != null) progressBar.Value = Math.Clamp(percent, 0, 100);
                });
                await Task.Run(() => manager.DownloadUpdatesAsync(update, ((IProgress<int>)progress).Report, cancellation.Token));
                downloaded = !cancellation.IsCancellationRequested;
                downloadPage.BoundDialog?.Close();
            }
            catch (Exception ex)
            {
                if (cancellation.IsCancellationRequested) return;
                Trace.TraceError("Downloading the update failed: " + ex);
                if (downloadPage.BoundDialog != null) downloadPage.Navigate(new TaskDialogPage
                {
                    Caption = "CodeWalker update",
                    Heading = "The update could not be downloaded",
                    Text = ex.Message,
                    Icon = TaskDialogIcon.Error,
                    Buttons = { TaskDialogButton.Close },
                });
            }
        };

        var quitButton = new TaskDialogButton("Update when I quit");
        var restartButton = new TaskDialogButton("Update and restart") { AllowCloseDialog = false };
        var alwaysCheckBox = new TaskDialogVerificationCheckBox("Always update when I quit, without asking");
        var askPage = new TaskDialogPage
        {
            Caption = "CodeWalker update",
            Heading = $"CodeWalker {update.TargetFullRelease.Version} is available",
            Text = $"You have version {manager.CurrentVersion}. You can keep working, and have the update installed once you close CodeWalker.",
            Icon = TaskDialogIcon.Information,
            AllowCancel = true,
            Buttons = { quitButton, restartButton, new TaskDialogButton("Not now") },
            DefaultButton = quitButton,
            Verification = alwaysCheckBox,
        };
        quitButton.Click += (_, _) => SaveAlways();
        restartButton.Click += (_, _) =>
        {
            SaveAlways();
            askPage.Navigate(downloadPage);
        };

        var result = TaskDialog.ShowDialog(owner, askPage);
        if (result == quitButton) return Choice.OnQuit;
        if (downloaded) return Choice.Restart;
        cancellation.Cancel();
        return Choice.NotNow;

        void SaveAlways()
        {
            if (alwaysCheckBox.Checked) UpdateOnQuit = true;
        }
    }

    /// <summary>
    /// The update replaces the whole program folder, and stops whatever still runs from it. Other CodeWalker
    /// windows can have unsaved work, so have the user close those first.
    /// </summary>
    private static bool WaitForOtherProcesses(Form owner)
    {
        while (GetOtherProcesses() is { Count: > 0 } others)
        {
            var message = "Close these programs to install the update:\n\n" + string.Join("\n", others);
            if (MessageBox.Show(owner, message, "CodeWalker update", MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) != DialogResult.Retry)
            {
                return false;
            }
        }
        return true;
    }

    private static List<string> GetOtherProcesses()
    {
        var names = new List<string>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == Environment.ProcessId || !process.ProcessName.StartsWith("CodeWalker", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if (process.MainModule?.FileName.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        names.Add(string.IsNullOrEmpty(process.MainWindowTitle) ? process.ProcessName : process.MainWindowTitle);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // it just exited, or runs as another user
                }
            }
        }
        return names;
    }

    /// <summary>False if one of the forms refused to close.</summary>
    private static bool CloseAllForms(Form mainForm)
    {
        // Forms owned by another form are closed along with it.
        foreach (var form in Application.OpenForms.Cast<Form>().Where(f => f != mainForm && f.Owner == null && f.Visible).ToArray())
        {
            form.Close();
            if (form.Visible) return false;
        }
        mainForm.Close();
        return !mainForm.Visible;
    }
}
