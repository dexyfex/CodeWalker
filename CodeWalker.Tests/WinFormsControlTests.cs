using System.Drawing;
using System.Numerics;
using System.Windows.Forms;
using CodeWalker.WinForms;

namespace CodeWalker.Tests;

/// <summary>
/// The CodeWalker.WinForms controls, created without showing them.
/// </summary>
public class WinFormsControlTests
{
    private sealed class SpringBox : ToolStripSpringTextBox
    {
        public Size Default => DefaultSize;
    }

    // GetPreferredSize used to read Owner.Orientation before checking for an owner.
    [Fact]
    public void Spring_text_box_without_owner_uses_default_size()
    {
        using var box = new SpringBox();

        Assert.Null(box.Owner);
        Assert.Equal(box.Default, box.GetPreferredSize(Size.Empty));
    }

    [Fact]
    public void Spring_text_box_on_vertical_strip_uses_default_size()
    {
        using var strip = new ToolStrip { LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow, Height = 300 };
        var box = new SpringBox();
        strip.Items.Add(box);

        Assert.Equal(box.Default, box.GetPreferredSize(Size.Empty));
    }

    [Fact]
    public void Spring_text_box_fills_horizontal_strip()
    {
        using var strip = new ToolStrip { Width = 400 };
        var box = new SpringBox();
        strip.Items.Add(box);

        Assert.True(box.GetPreferredSize(Size.Empty).Width > box.Default.Width);
    }

    [Fact]
    public void Quaternion_box_raises_value_changed_with_event_args()
    {
        using var box = new QuaternionBox();
        var textBox = Assert.IsType<TextBox>(Assert.Single(box.Controls.Find("QuaternionTextBox", true)));
        object? sender = null;
        EventArgs? args = null;
        box.ValueChanged += (s, e) => (sender, args) = (s, e);

        textBox.Text = "0, 0, 0.5, 0.5";

        Assert.Same(box, sender);
        Assert.Same(EventArgs.Empty, args);
        Assert.Equal(new Quaternion(0, 0, 0.5f, 0.5f), box.Value);
    }

    [Fact]
    public void Quaternion_box_value_setter_does_not_raise_value_changed()
    {
        using var box = new QuaternionBox();
        int raised = 0;
        box.ValueChanged += (_, _) => raised++;

        box.Value = new Quaternion(0, 0, 0.5f, 0.5f);

        Assert.Equal(0, raised);
    }
}
