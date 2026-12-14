namespace ComunicacaoChecker;

internal sealed partial class MainForm
{
    private ComboBox ChoiceField(string name)
    {
        var field = new ComboBox
        {
            AccessibleName = name, DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed,
            BackColor = CheckerTheme.Surface, ForeColor = Ink, Font = CheckerTheme.Body, ItemHeight = Px(30)
        };
        field.DrawItem += (_, e) =>
        {
            var selected = (e.State & DrawItemState.Selected) != 0;
            var edit = (e.State & DrawItemState.ComboBoxEdit) != 0;
            var highContrast = SystemInformation.HighContrast;
            var background = selected && !edit
                ? CheckerTheme.Tint : CheckerTheme.Surface;
            var foreground = !field.Enabled ? SystemColors.GrayText
                : selected && !edit && highContrast ? SystemColors.HighlightText : Ink;
            CheckerTheme.Fill(e.Graphics, e.Bounds, background);
            if (e.Index >= 0 && e.Index < field.Items.Count)
                TextRenderer.DrawText(e.Graphics, field.GetItemText(field.Items[e.Index]), field.Font,
                    Rectangle.Inflate(e.Bounds, -Px(10), 0), foreground, CheckerTheme.SingleLine);
            e.DrawFocusRectangle();
        };
        return field;
    }

    private void StyleStepTable(ListView table)
    {
        table.BackColor = CheckerTheme.Surface;
        table.ForeColor = Ink;
        table.Font = CheckerTheme.Body;
        table.BorderStyle = BorderStyle.FixedSingle;
        table.OwnerDraw = !SystemInformation.HighContrast;
        table.ShowItemToolTips = true;
        var spacing = new ImageList { ImageSize = new Size(1, Px(37)) };
        using (var spacer = new Bitmap(1, spacing.ImageSize.Height))
        {
            spacing.Images.Add(spacer);
            _ = spacing.Handle;
        }
        table.SmallImageList = spacing;
        table.Disposed += (_, _) => spacing.Dispose();

        table.DrawColumnHeader += (_, e) =>
        {
            // Cabeçalho discreto: legenda em semibold pequeno sobre fundo neutro, linha de 1 px embaixo.
            CheckerTheme.Fill(e.Graphics, e.Bounds, CheckerTheme.SurfaceAlt);
            CheckerTheme.Fill(e.Graphics, new Rectangle(e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Width, 1), CheckerTheme.Line);
            var left = e.ColumnIndex == 0 ? Px(34) : Px(12);
            TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? "", CheckerTheme.CaptionStrong,
                new Rectangle(e.Bounds.Left + left, e.Bounds.Top, Math.Max(0, e.Bounds.Width - left - Px(6)), e.Bounds.Height), Muted, CheckerTheme.SingleLine);
        };
        table.DrawSubItem += (_, e) =>
        {
            if (e.Item?.Tag is not Step step || e.SubItem is null) { e.DrawDefault = true; return; }
            var selected = e.Item.Selected;
            var background = selected ? CheckerTheme.Tint : CheckerTheme.Surface;
            var g = e.Graphics;
            CheckerTheme.Fill(g, e.Bounds, background);
            CheckerTheme.Fill(g, new Rectangle(e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Width, 1), CheckerTheme.Line);
            var textBounds = Rectangle.Inflate(e.Bounds, -Px(12), 0);
            if (e.ColumnIndex == 0)
            {
                // Trilho da operação: linha vertical contínua entre as etapas e um nó na cor do estado.
                var x = e.Bounds.Left + Px(17);
                var last = e.ItemIndex == table.Items.Count - 1;
                var mid = e.Bounds.Top + e.Bounds.Height / 2;
                var top = e.ItemIndex == 0 ? mid : e.Bounds.Top;
                var bottom = last ? mid : e.Bounds.Bottom;
                if (bottom > top) CheckerTheme.Fill(g, new Rectangle(x - Px(1), top, Math.Max(1, Px(2)), bottom - top), CheckerTheme.Rail);
                var node = Px(10);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(StepColor(step)))
                using (var ring = new Pen(background, Px(2)))
                {
                    var circle = new Rectangle(x - node / 2, mid - node / 2, node, node);
                    g.FillEllipse(brush, circle);
                    g.DrawEllipse(ring, Rectangle.Inflate(circle, 1, 1));
                }
                if (selected) CheckerTheme.Fill(g, new Rectangle(e.Bounds.Left, e.Bounds.Top, Px(3), e.Bounds.Height), Accent);
                if (selected && table.Focused && e.Item.Focused)
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(e.Bounds, -Px(4), -Px(3)), Ink, background);
                textBounds = new Rectangle(e.Bounds.Left + Px(34), e.Bounds.Top, Math.Max(0, e.Bounds.Width - Px(40)), e.Bounds.Height);
                TextRenderer.DrawText(g, e.SubItem.Text, CheckerTheme.ListName, textBounds, Ink, CheckerTheme.SingleLine);
                return;
            }
            if (e.ColumnIndex == 1 && textBounds.Width > Px(12))
            {
                // Selo de estado: cor + ícone + texto, para nunca depender só da cor.
                CheckerTheme.Badge(g, e.SubItem.Text, CheckerTheme.GlyphFor(step), CheckerTheme.ToneFor(step), textBounds, DeviceDpi);
                return;
            }
            TextRenderer.DrawText(g, e.SubItem.Text, table.Font, textBounds, Muted, CheckerTheme.SingleLine);
        };
    }

    private TabControl ReportTabControl()
    {
        var tabs = new TabControl
        {
            Height = Px(360), AccessibleName = "Seções do relatório", Font = CheckerTheme.Section,
            Padding = new System.Drawing.Point(Px(14), Px(7))
        };
        if (SystemInformation.HighContrast) return tabs;
        tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
        tabs.DrawItem += (_, e) =>
        {
            if ((uint)e.Index >= (uint)tabs.TabPages.Count) return;
            var selected = e.Index == tabs.SelectedIndex;
            // Abas sublinhadas: a ativa ganha texto em azul e barra de 3 px; as demais ficam neutras sobre a tela.
            CheckerTheme.Fill(e.Graphics, Rectangle.Inflate(e.Bounds, 2, 2), selected ? CheckerTheme.Surface : Background);
            if (selected)
                CheckerTheme.Fill(e.Graphics, new Rectangle(e.Bounds.Left + Px(6), e.Bounds.Bottom - Px(3), e.Bounds.Width - Px(12), Px(3)), Accent);
            TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font,
                Rectangle.Inflate(e.Bounds, -Px(8), -Px(2)), selected ? Accent : Muted,
                CheckerTheme.SingleLine | TextFormatFlags.HorizontalCenter);
            if (selected && tabs.Focused) e.DrawFocusRectangle();
        };
        return tabs;
    }

    private static Color StepBackground(Step step) => CheckerTheme.Fill(CheckerTheme.ToneFor(step));
}
