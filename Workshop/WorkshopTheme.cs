namespace Workshop;

/// <summary>Shared colors for the Workshop shell, including nested Inspector panels.</summary>
internal static class WorkshopTheme
{
    private static readonly Color PanelColor = Color.FromArgb(56, 56, 56);
    private static readonly Color Input = Color.FromArgb(42, 42, 42);
    private static readonly Color ButtonFace = Color.FromArgb(80, 80, 80);
    private static readonly Color Hover = Color.FromArgb(100, 100, 100);
    private static readonly Color Accent = Color.FromArgb(62, 95, 132);

    public static void Apply(Form form)
    {
        if (SystemInformation.HighContrast) return;
        form.BackColor = PanelColor;
        form.ForeColor = Color.Gainsboro;
        StyleChildren(form);
    }

    private static void StyleChildren(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            switch (control)
            {
                case Button button:
                    button.FlatStyle = FlatStyle.Flat;
                    button.UseVisualStyleBackColor = false;
                    button.BackColor = ButtonFace;
                    button.ForeColor = Color.Gainsboro;
                    button.FlatAppearance.BorderColor = Color.FromArgb(35, 35, 35);
                    button.FlatAppearance.MouseOverBackColor = Hover;
                    button.FlatAppearance.MouseDownBackColor = Accent;
                    break;
                case CheckBox check:
                    check.ForeColor = Color.Gainsboro;
                    break;
                case TextBoxBase or NumericUpDown or ComboBox or ListBox or TreeView:
                    control.BackColor = Input;
                    control.ForeColor = Color.Gainsboro;
                    if (control is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
                    break;
                case TabPage page:
                    page.UseVisualStyleBackColor = false;
                    if (page.BackColor.IsSystemColor) page.BackColor = PanelColor;
                    StyleChildren(page);
                    break;
                case TabControl or Panel or GroupBox:
                    StyleChildren(control);
                    break;
            }
        }
    }

    public static void StyleTool(Button button, bool active)
    {
        bool contrast = SystemInformation.HighContrast;
        Color selected = contrast ? SystemColors.Highlight : Accent;
        Color normal = contrast ? SystemColors.Control : PanelColor;
        Color hover = contrast ? SystemColors.ControlLightLight : Hover;
        button.BackColor = active ? selected : normal;
        Color activeText = contrast ? SystemColors.HighlightText : Color.White;
        Color normalText = contrast ? SystemColors.ControlText : Color.Gainsboro;
        button.ForeColor = active ? activeText : normalText;
        button.FlatAppearance.MouseOverBackColor = active ? selected : hover;
        button.FlatAppearance.MouseDownBackColor = selected;
    }
}
