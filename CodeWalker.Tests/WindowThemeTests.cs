using System.Drawing;
using System.Windows.Forms;

namespace CodeWalker.Tests;

/// <summary>
/// The Blue/Light/Dark themes RPF Explorer styles its menus, toolbar and status bar with.
/// </summary>
public class WindowThemeTests
{
    [Theory]
    [InlineData("Blue")]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void FromName_finds_each_theme(string name)
    {
        Assert.Equal(name, WindowTheme.FromName(name)?.Name);
    }

    [Theory]
    [InlineData("Windows")]
    [InlineData("System")]
    [InlineData("")]
    public void FromName_returns_null_for_the_Windows_theme(string name)
    {
        Assert.Null(WindowTheme.FromName(name));
    }

    [Fact]
    public void Only_Dark_is_dark()
    {
        Assert.True(WindowTheme.Dark.IsDark);
        Assert.False(WindowTheme.Light.IsDark);
        Assert.False(WindowTheme.Blue.IsDark);
    }

    [Fact]
    public void Apply_and_Reset_switch_the_strips_renderer()
    {
        using var menu = new MenuStrip();
        using var toolbar = new ToolStrip();
        using var status = new StatusStrip();

        WindowTheme.Dark.Apply(menu, toolbar, status);

        Assert.All([menu, toolbar, status], s => Assert.Equal(ToolStripRenderMode.Custom, s.RenderMode));
        Assert.Same(menu.Renderer, toolbar.Renderer);
        Assert.IsAssignableFrom<ToolStripProfessionalRenderer>(menu.Renderer);

        WindowTheme.Reset(menu, toolbar, status);

        Assert.All([menu, toolbar, status], s => Assert.Equal(ToolStripRenderMode.ManagerRenderMode, s.RenderMode));
    }

    public static TheoryData<string> Themes => ["Blue", "Light", "Dark"];

    [Theory]
    [MemberData(nameof(Themes))]
    public void Strips_are_drawn_in_the_theme_colours(string name)
    {
        var theme = WindowTheme.FromName(name)!;
        using var menu = new MenuStrip { Size = new Size(200, 24) };
        using var toolbar = new ToolStrip { Size = new Size(200, 25) };
        using var status = new StatusStrip { Size = new Size(200, 22), SizingGrip = false };
        menu.Items.Add("File");
        toolbar.Items.Add(new ToolStripButton("Back") { DisplayStyle = ToolStripItemDisplayStyle.Text });
        status.Items.Add("Ready");
        theme.Apply(menu, toolbar, status);

        Assert.Equal(theme.MenuBar.ToArgb(), Draw(menu).GetPixel(190, 12).ToArgb());
        Assert.Equal(theme.Toolbar.ToArgb(), Draw(toolbar).GetPixel(190, 12).ToArgb());
        Assert.Equal(theme.StatusBar.ToArgb(), Draw(status).GetPixel(190, 11).ToArgb());
        // flat: no border along the bottom edge
        Assert.Equal(theme.Toolbar.ToArgb(), Draw(toolbar).GetPixel(190, 24).ToArgb());
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void Menu_popup_draws_check_marks_in_the_text_colour(string name)
    {
        var theme = WindowTheme.FromName(name)!;
        using var menu = new MenuStrip();
        var file = new ToolStripMenuItem("File");
        menu.Items.Add(file);
        file.DropDownItems.Add(new ToolStripMenuItem("Checked") { Checked = true });
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(new ToolStripMenuItem("Disabled") { Enabled = false });
        file.DropDownItems.Add(new ToolStripMenuItem("Checked image", new Bitmap(16, 16)) { Checked = true });
        theme.Apply(menu);

        var dropDown = file.DropDown;
        Assert.Same(menu.Renderer, dropDown.Renderer);
        dropDown.PerformLayout();
        using var bitmap = Draw(dropDown);

        var check = file.DropDownItems[0].Bounds;
        var pixels = Enumerable.Range(check.Left, 24).SelectMany(x => Enumerable.Range(check.Top, check.Height).Select(y => bitmap.GetPixel(x, y)));
        Assert.Contains(pixels, p => Distance(p, theme.Text) < 60);
        Assert.Equal(theme.Popup.ToArgb(), bitmap.GetPixel(dropDown.Width - 6, check.Top + (check.Height / 2)).ToArgb());
    }

    [Fact]
    public void SetTheme_colours_controls_for_Dark_and_back_for_Windows()
    {
        using var form = new Form();
        var textBox = new TextBox();
        var tree = new TreeView();
        form.Controls.Add(new Panel { Controls = { textBox, tree } });

        FormTheme.SetTheme(form, WindowTheme.Dark);

        Assert.Equal(WindowTheme.Dark.Background, form.BackColor);
        Assert.Equal(Color.White, form.ForeColor);
        Assert.Equal(Color.FromArgb(72, 75, 82), textBox.BackColor);
        Assert.Equal(WindowTheme.Dark.Background, tree.BackColor);
        Assert.Equal(Color.White, tree.LineColor);

        FormTheme.SetTheme(form, (WindowTheme?)null);

        Assert.Equal(SystemColors.Control, form.BackColor);
        Assert.Equal(SystemColors.ControlText, form.ForeColor);
        Assert.Equal(SystemColors.Window, textBox.BackColor);
        Assert.Equal(SystemColors.Window, tree.BackColor);
    }

    [Fact]
    public void SetTheme_leaves_Light_and_Blue_forms_in_Windows_colours()
    {
        using var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        FormTheme.SetTheme(form, WindowTheme.Blue);

        Assert.Equal(SystemColors.Control, form.BackColor);
        Assert.Equal(SystemColors.Window, textBox.BackColor);
    }

    private static Bitmap Draw(Control control)
    {
        var bitmap = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));
        return bitmap;
    }

    private static int Distance(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
}
