using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms.Design;

namespace AlienSkies.Screensaver.Settings;

/// <summary>
/// PropertyGrid drop-down for the long pick-lists (thousands of planets, thousands of stars). The grid's own list
/// highlights the current value but, in a list this long, often leaves it scrolled out of sight, so the drop-down
/// looks as if nothing is chosen. This one opens with the current value selected and scrolled into the middle,
/// and has a filter box: type part of a name to narrow the list, Enter or a click to choose, Esc to cancel.
/// Choices come from the property's TypeConverter. Attached by name from SaverSettings and ImaginaryPlanet.
/// </summary>
public sealed class PickListEditor : UITypeEditor
{
    public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext? context) => UITypeEditorEditStyle.DropDown;

    public override bool IsDropDownResizable => true;

    public override object? EditValue(ITypeDescriptorContext? context, IServiceProvider provider, object? value)
    {
        if (provider.GetService(typeof(IWindowsFormsEditorService)) is not IWindowsFormsEditorService service ||
            context?.PropertyDescriptor?.Converter is not { } converter ||
            !converter.GetStandardValuesSupported(context))
            return value;

        string[] all = converter.GetStandardValues(context)?.Cast<object>().Select(v => v.ToString() ?? "").ToArray() ?? [];
        bool exclusive = converter.GetStandardValuesExclusive(context);
        string current = value?.ToString() ?? "";

        using var picker = new Picker(all, current);
        object? result = value;
        picker.Chosen += chosen =>
        {
            if (chosen is not null || !exclusive) result = chosen ?? picker.FilterText;
            service.CloseDropDown();
        };
        picker.Cancelled += service.CloseDropDown;
        service.DropDownControl(picker);
        return result;
    }

    private sealed class Picker : UserControl
    {
        private readonly string[] _all;
        private readonly string _current;
        private readonly TextBox _filter = new() { Dock = DockStyle.Top, PlaceholderText = "Type to filter" };
        private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };

        /// <summary>The chosen item, or null when Enter was pressed in the filter box with nothing in the list.</summary>
        public event Action<string?>? Chosen;
        public event Action? Cancelled;
        public string FilterText => _filter.Text.Trim();

        public Picker(string[] all, string current)
        {
            _all = all;
            _current = current;
            Size = new Size(LogicalToDeviceUnits(380), LogicalToDeviceUnits(360));
            Controls.Add(_list);
            Controls.Add(_filter);
            ActiveControl = _filter;

            Fill(_all);

            _filter.TextChanged += (_, _) =>
            {
                var text = FilterText;
                Fill(text.Length == 0 ? _all : _all.Where(n => n.Contains(text, StringComparison.OrdinalIgnoreCase)).ToArray());
                if (text.Length == 0) ScrollToCurrent();
                else if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            };
            _filter.KeyDown += (_, e) =>
            {
                if (e.KeyCode is Keys.Down or Keys.Up or Keys.PageDown or Keys.PageUp && _list.Items.Count > 0)
                {
                    int step = e.KeyCode switch { Keys.Down => 1, Keys.Up => -1, Keys.PageDown => 10, _ => -10 };
                    _list.SelectedIndex = Math.Clamp(_list.SelectedIndex + step, 0, _list.Items.Count - 1);
                    e.Handled = e.SuppressKeyPress = true;
                }
            };
            _list.MouseClick += (_, e) =>
            {
                if (_list.IndexFromPoint(e.Location) >= 0) Choose();
            };

            // Select and centre the current value only once the drop-down has its final size; before that the list
            // doesn't know how many rows are visible and the selection can land out of view.
            HandleCreated += (_, _) => BeginInvoke(ScrollToCurrent);
        }

        // Enter and Esc reach here (from the filter box or the list) before the grid's drop-down holder sees them.
        protected override bool ProcessDialogKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Enter: Choose(); return true;
                case Keys.Escape: Cancelled?.Invoke(); return true;
                default: return base.ProcessDialogKey(keyData);
            }
        }

        private void Fill(string[] items)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            _list.Items.AddRange(items);
            _list.EndUpdate();
        }

        private void ScrollToCurrent()
        {
            int index = -1;
            for (int i = 0; i < _list.Items.Count; i++)
                if (string.Equals((string)_list.Items[i], _current, StringComparison.OrdinalIgnoreCase)) { index = i; break; }
            if (index < 0) return;
            _list.SelectedIndex = index;
            int visible = Math.Max(1, _list.ClientSize.Height / Math.Max(1, _list.ItemHeight));
            _list.TopIndex = Math.Max(0, index - visible / 2);
        }

        private void Choose() => Chosen?.Invoke(_list.SelectedItem as string);
    }
}
