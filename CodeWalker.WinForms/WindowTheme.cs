using System;
using System.Drawing;
using System.Windows.Forms;

namespace CodeWalker;

/// <summary>
/// The Blue, Light and Dark window themes, in Visual Studio 2015's colours. Styles a form's menus, toolbars and
/// status bar without DockPanelSuite, for windows that don't dock (ProjectForm uses DockPanelSuite's own themes).
/// </summary>
public sealed class WindowTheme
{
    public required string Name { get; init; }
    public bool IsDark { get; init; }

    /// <summary>The window behind its panels (DockPanelSuite's MainWindowActive background).</summary>
    public required Color Background { get; init; }
    public required Color MenuBar { get; init; }
    public required Color Toolbar { get; init; }
    public required Color Text { get; init; }
    public required Color DisabledText { get; init; }
    public required Color Popup { get; init; }
    public required Color PopupBorder { get; init; }
    public required Color Separator { get; init; }
    public required Color Grip { get; init; }
    public required Color Hover { get; init; }
    public required Color HoverBorder { get; init; }
    public required Color Pressed { get; init; }
    public required Color PressedText { get; init; }
    public required Color StatusBar { get; init; }
    public required Color StatusText { get; init; }

    public static WindowTheme Blue { get; } = new()
    {
        Name = "Blue",
        Background = Rgb(0x293955),
        MenuBar = Rgb(0xD6DBE9),
        Toolbar = Rgb(0xCFD6E5),
        Text = Rgb(0x1B293E),
        DisabledText = Rgb(0x808080),
        Popup = Rgb(0xE9ECEE),
        PopupBorder = Rgb(0x9BA7B7),
        Separator = Rgb(0xBEC3CB),
        Grip = Rgb(0x606C85),
        Hover = Rgb(0xFDF4BF),
        HoverBorder = Rgb(0xE5C365),
        Pressed = Rgb(0xFFF29D),
        PressedText = Rgb(0x1B293E),
        StatusBar = Rgb(0x007ACC),
        StatusText = Color.White,
    };

    public static WindowTheme Light { get; } = new()
    {
        Name = "Light",
        Background = Rgb(0xEEEEF2),
        MenuBar = Rgb(0xEEEEF2),
        Toolbar = Rgb(0xEEEEF2),
        Text = Rgb(0x1E1E1E),
        DisabledText = Rgb(0xA2A4A5),
        Popup = Rgb(0xF6F6F6),
        PopupBorder = Rgb(0xCCCEDB),
        Separator = Rgb(0xCCCEDB),
        Grip = Rgb(0x999999),
        Hover = Rgb(0xC9DEF5),
        HoverBorder = Rgb(0xC9DEF5),
        Pressed = Rgb(0x007ACC),
        PressedText = Color.White,
        StatusBar = Rgb(0x007ACC),
        StatusText = Color.White,
    };

    public static WindowTheme Dark { get; } = new()
    {
        Name = "Dark",
        IsDark = true,
        Background = Rgb(0x2D2D30),
        MenuBar = Rgb(0x2D2D30),
        Toolbar = Rgb(0x2D2D30),
        Text = Rgb(0xF1F1F1),
        DisabledText = Rgb(0x6D6D6D),
        Popup = Rgb(0x1B1B1C),
        PopupBorder = Rgb(0x333337),
        Separator = Rgb(0x3F3F46),
        Grip = Rgb(0x46464A),
        Hover = Rgb(0x3E3E40),
        HoverBorder = Rgb(0x3E3E40),
        Pressed = Rgb(0x007ACC),
        PressedText = Color.White,
        StatusBar = Rgb(0x007ACC),
        StatusText = Color.White,
    };

    /// <summary>The theme with this name (Blue, Light or Dark), or null for the Windows theme.</summary>
    public static WindowTheme? FromName(string name) => name switch
    {
        "Blue" => Blue,
        "Light" => Light,
        "Dark" => Dark,
        _ => null,
    };

    public void Apply(params ReadOnlySpan<ToolStrip> strips)
    {
        var renderer = new Renderer(this);
        foreach (var strip in strips)
        {
            strip.Renderer = renderer;
        }
    }

    /// <summary>Gives the strips back the Windows look.</summary>
    public static void Reset(params ReadOnlySpan<ToolStrip> strips)
    {
        foreach (var strip in strips)
        {
            strip.RenderMode = ToolStripRenderMode.ManagerRenderMode;
        }
    }

    private static Color Rgb(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));

    private sealed class Renderer : ToolStripProfessionalRenderer
    {
        private readonly WindowTheme theme;

        public Renderer(WindowTheme theme) : base(new Colors(theme))
        {
            this.theme = theme;
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = (e.ToolStrip is StatusStrip) ? theme.StatusText
                : !e.Item.Enabled ? theme.DisabledText
                : (e.Item.Pressed && e.Item is not ToolStripMenuItem) ? theme.PressedText
                : theme.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = (e.Item?.Enabled == false) ? theme.DisabledText : theme.Text;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // menu bar, toolbar and status bar are flat; only popups get a border
            if (e.ToolStrip is ToolStripDropDown)
            {
                base.OnRenderToolStripBorder(e);
            }
        }
    }

    private sealed class Colors(WindowTheme t) : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin => t.MenuBar;
        public override Color MenuStripGradientEnd => t.MenuBar;
        public override Color MenuBorder => t.PopupBorder;
        public override Color MenuItemBorder => t.HoverBorder;
        public override Color MenuItemSelected => t.Hover;
        public override Color MenuItemSelectedGradientBegin => t.Hover;
        public override Color MenuItemSelectedGradientEnd => t.Hover;
        public override Color MenuItemPressedGradientBegin => t.Popup;
        public override Color MenuItemPressedGradientMiddle => t.Popup;
        public override Color MenuItemPressedGradientEnd => t.Popup;

        public override Color ToolStripDropDownBackground => t.Popup;
        public override Color ImageMarginGradientBegin => t.Popup;
        public override Color ImageMarginGradientMiddle => t.Popup;
        public override Color ImageMarginGradientEnd => t.Popup;

        public override Color ToolStripGradientBegin => t.Toolbar;
        public override Color ToolStripGradientMiddle => t.Toolbar;
        public override Color ToolStripGradientEnd => t.Toolbar;
        public override Color ToolStripBorder => t.Toolbar;
        public override Color OverflowButtonGradientBegin => t.Toolbar;
        public override Color OverflowButtonGradientMiddle => t.Toolbar;
        public override Color OverflowButtonGradientEnd => t.Toolbar;
        public override Color ToolStripContentPanelGradientBegin => t.Background;
        public override Color ToolStripContentPanelGradientEnd => t.Background;
        public override Color ToolStripPanelGradientBegin => t.Background;
        public override Color ToolStripPanelGradientEnd => t.Background;

        public override Color ButtonSelectedHighlight => t.Hover;
        public override Color ButtonSelectedHighlightBorder => t.HoverBorder;
        public override Color ButtonSelectedBorder => t.HoverBorder;
        public override Color ButtonSelectedGradientBegin => t.Hover;
        public override Color ButtonSelectedGradientMiddle => t.Hover;
        public override Color ButtonSelectedGradientEnd => t.Hover;
        public override Color ButtonPressedHighlight => t.Pressed;
        public override Color ButtonPressedHighlightBorder => t.Pressed;
        public override Color ButtonPressedBorder => t.Pressed;
        public override Color ButtonPressedGradientBegin => t.Pressed;
        public override Color ButtonPressedGradientMiddle => t.Pressed;
        public override Color ButtonPressedGradientEnd => t.Pressed;
        public override Color ButtonCheckedHighlight => t.Hover;
        public override Color ButtonCheckedHighlightBorder => t.HoverBorder;
        public override Color ButtonCheckedGradientBegin => t.Hover;
        public override Color ButtonCheckedGradientMiddle => t.Hover;
        public override Color ButtonCheckedGradientEnd => t.Hover;
        public override Color CheckBackground => t.Hover;
        public override Color CheckSelectedBackground => t.Hover;
        public override Color CheckPressedBackground => t.Hover;

        public override Color SeparatorDark => t.Separator;
        public override Color SeparatorLight => Color.Transparent;
        public override Color GripDark => t.Grip;
        public override Color GripLight => Color.Transparent;

        public override Color StatusStripGradientBegin => t.StatusBar;
        public override Color StatusStripGradientEnd => t.StatusBar;
    }
}
