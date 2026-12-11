using System;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Pynx
{
    internal static class Style
    {
        public static readonly Color Canvas = Color.FromArgb(239, 235, 229);
        public static readonly Color Surface = Color.White;
        public static readonly Color Ink = Color.FromArgb(17, 17, 17);
        public static readonly Color Accent = Color.FromArgb(28, 27, 25);
        public static readonly Color Pale = Color.FromArgb(232, 227, 220);
        public static readonly Color Muted = Color.FromArgb(107, 101, 93);
        public static readonly Font Body = new Font("Segoe UI", 10);
        public static readonly Font Title = new Font("Segoe UI", 25);
        public static readonly Font Metric = new Font("Segoe UI Semibold", 19);
        public static readonly Font Heading = new Font("Segoe UI Semibold", 15);

        public static Button Button(string caption, bool primary = false)
        {
            var button = new Button
            {
                Text = caption, AutoSize = true, MinimumSize = new Size(86, 34), FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Accent : Surface, ForeColor = primary ? Color.White : Ink,
                Padding = new Padding(7, 1, 7, 1), Margin = new Padding(0, 2, 7, 2)
            };
            button.FlatAppearance.BorderColor = Pale;
            return button;
        }

        public static DataGridView Grid(bool editable = false)
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, BackgroundColor = Surface, BorderStyle = BorderStyle.None, GridColor = Pale,
                RowHeadersVisible = false, AllowUserToResizeRows = false, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, ReadOnly = !editable, MultiSelect = false,
                SelectionMode = editable ? DataGridViewSelectionMode.CellSelect : DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
                EnableHeadersVisualStyles = false, ColumnHeadersHeight = 36
            };
            grid.RowTemplate.Height = 31;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Pale;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(218, 210, 199);
            grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Canvas;
            return grid;
        }

        public static string TextOf(DataRow row, string column)
        {
            return Convert.ToString(row[column], CultureInfo.CurrentCulture);
        }

        public static int Number(DataRow row, string column)
        {
            return row.IsNull(column) ? 0 : Convert.ToInt32(row[column], CultureInfo.InvariantCulture);
        }

        public static decimal Money(DataRow row, string column)
        {
            return row.IsNull(column) ? 0 : Convert.ToDecimal(row[column], CultureInfo.InvariantCulture);
        }
    }

    internal sealed class Editor : Form
    {
        private readonly TableLayoutPanel fields = new TableLayoutPanel();
        private readonly Button confirm;

        public Editor(string title, string commit, string context = "")
        {
            Text = title;
            Font = Style.Body;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(640, 530);
            MinimumSize = new Size(600, 430);
            BackColor = Style.Canvas;
            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 59, Padding = new Padding(12, 8, 8, 0) };
            confirm = Style.Button(commit, true);
            var cancel = Style.Button("Cancel");
            cancel.DialogResult = DialogResult.Cancel;
            footer.Controls.Add(confirm);
            footer.Controls.Add(cancel);
            CancelButton = cancel;
            AcceptButton = confirm;
            fields.ColumnCount = 2;
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            fields.AutoSize = true;
            fields.Dock = DockStyle.Top;
            fields.Padding = new Padding(12);
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            scroll.Controls.Add(fields);
            Controls.Add(scroll);
            Controls.Add(footer);
            var heading = new Label
            {
                Text = string.IsNullOrWhiteSpace(context) ? title : context,
                Dock = DockStyle.Top, Height = 70, Padding = new Padding(14, 12, 14, 4),
                Font = string.IsNullOrWhiteSpace(context) ? Style.Heading : Style.Body, ForeColor = Style.Ink
            };
            Controls.Add(heading);
        }

        public TextBox TextField(string label, string value = "", int max = 150, bool multiline = false)
        {
            var control = new TextBox { Text = value, MaxLength = max, Multiline = multiline, Height = multiline ? 75 : 28 };
            Add(label, control);
            return control;
        }

        public NumericUpDown Quantity(string label, decimal value = 0, decimal minimum = 0, decimal maximum = 1000000, int places = 0)
        {
            var control = new NumericUpDown
            {
                DecimalPlaces = places, Minimum = minimum, Maximum = maximum,
                Value = Math.Max(minimum, Math.Min(maximum, value)), ThousandsSeparator = true
            };
            Add(label, control);
            return control;
        }

        public DateTimePicker Date(string label, DateTime value)
        {
            var control = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = value };
            Add(label, control);
            return control;
        }

        public ComboBox Choice(string label, string[] choices)
        {
            var control = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            control.Items.AddRange(choices);
            if (choices.Length > 0) control.SelectedIndex = 0;
            Add(label, control);
            return control;
        }

        public void Add(string caption, Control control)
        {
            int row = fields.RowCount++;
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var label = new Label { Text = caption, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            control.Dock = DockStyle.Top;
            control.Margin = new Padding(5, 5, 5, 7);
            fields.Controls.Add(label, 0, row);
            fields.Controls.Add(control, 1, row);
        }

        public bool Run(IWin32Window owner, Action save)
        {
            confirm.Click += (sender, e) =>
            {
                try
                {
                    save();
                    DialogResult = DialogResult.OK;
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            };
            return ShowDialog(owner) == DialogResult.OK;
        }

        public static DateTime Month(DateTime date)
        {
            return new DateTime(date.Year, date.Month, 1);
        }
    }
}
