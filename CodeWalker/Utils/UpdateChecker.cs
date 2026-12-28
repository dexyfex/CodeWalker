#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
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

    /// <summary>The downloaded update that <see cref="ApplyPendingUpdate"/> installs once the main form has closed.</summary>
    private static VelopackAsset? pendingUpdate;
    private static UpdateManager? manager;

    /// <summary>Checks for an update in the background, once <paramref name="mainForm"/> is on screen.</summary>
    public static void CheckWhenShown(Form mainForm)
    {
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

        if (!ShowUpdateDialog(mainForm, manager, update)) return;
        if (!WaitForOtherProcesses(mainForm)) return;

        // Close everything the normal way, so windows with unsaved changes can still ask about them.
        pendingUpdate = update.TargetFullRelease;
        if (!CloseAllForms(mainForm))
        {
            pendingUpdate = null;
        }
    }

    /// <summary>
    /// Installs the update the user agreed to, if any, and starts the same program again with the same arguments.
    /// Doesn't return in that case.
    /// </summary>
    public static void ApplyPendingUpdate(string[] args)
    {
        if (pendingUpdate == null || manager == null) return;
        try
        {
            manager.ApplyUpdatesAndRestart(pendingUpdate, InstalledPrograms.GetRestartArguments(args));
        }
        catch (Exception ex)
        {
            Trace.TraceError("Installing the update failed: " + ex);
            MessageBox.Show("The update could not be installed.\n" + ex.Message, "CodeWalker update", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static UpdateManager CreateManager()
    {
        // Only CodeWalker.exe runs VelopackApp, which sets the locator. The other programs have to create it.
        var locator = VelopackLocator.IsCurrentSet ? VelopackLocator.Current : VelopackLocator.CreateDefaultForPlatform();

        // Pre-releases are only offered to people who already run one.
        var isPrerelease = locator.CurrentlyInstalledVersion is { IsPrerelease: true };
        return new UpdateManager(new GithubSource(RepositoryUrl, null, isPrerelease), null, locator);
    }

    /// <summary>Asks whether to update, and downloads the update if so. True once it's downloaded.</summary>
    private static bool ShowUpdateDialog(Form owner, UpdateManager manager, UpdateInfo update)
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

        var updateButton = new TaskDialogButton("Update and restart") { AllowCloseDialog = false };
        var askPage = new TaskDialogPage
        {
            Caption = "CodeWalker update",
            Heading = $"CodeWalker {update.TargetFullRelease.Version} is available",
            Text = $"You have version {manager.CurrentVersion}.",
            Icon = TaskDialogIcon.Information,
            AllowCancel = true,
            Buttons = { updateButton, new TaskDialogButton("Not now") },
            DefaultButton = updateButton,
        };
        updateButton.Click += (_, _) => askPage.Navigate(downloadPage);

        TaskDialog.ShowDialog(owner, askPage);
        if (!downloaded) cancellation.Cancel();
        return downloaded;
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
