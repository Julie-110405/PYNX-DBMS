using System;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;
using static Pynx.MockStore;

namespace Pynx
{
    internal sealed class RequestEditor : Form
    {
        private readonly MockStore store;
        private readonly string role;
        private readonly int id;
        private readonly string kind;
        private readonly TextBox title = new TextBox { MaxLength = 150 };
        private readonly ComboBox category = new ComboBox { MaxLength=80,DropDownStyle=ComboBoxStyle.DropDown };
        private readonly TextBox purpose = new TextBox { MaxLength = 1000, Multiline = true, Height = 59 };
        private readonly DateTimePicker neededBy = new DateTimePicker { Format = DateTimePickerFormat.Short };
        private readonly ComboBox product = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330 };
        private readonly NumericUpDown quantity = new NumericUpDown { Minimum = 1, Maximum = 1000000, Value = 1, Width = 84 };
        private readonly DataGridView grid = Style.Grid();
        private readonly DataTable lines = new DataTable();
        private readonly Action<int> embeddedSaved;
        public int SavedId { get; private set; }

        public RequestEditor(MockStore store, string role, string kind, DataRow draft, Action<int> embeddedSaved = null,
            string preselectedSku = null, bool duplicate = false)
        {
            this.embeddedSaved=embeddedSaved;
            bool embedded=embeddedSaved!=null;
            this.store = store;
            this.role = role;
            this.kind = kind;
            id = draft == null || duplicate ? 0 : Style.Number(draft, "Id");
            Text = (draft == null ? "New " : "Edit ") + kind.ToLowerInvariant() + " request";
            Font = Style.Body;
            BackColor = Style.Canvas;
            ClientSize = new Size(790, 540);
            MinimumSize = new Size(740, 470);
            StartPosition = FormStartPosition.CenterParent;
            if(embedded)
            {
                TopLevel=false;
                FormBorderStyle=FormBorderStyle.None;
                MinimumSize=Size.Empty;
                BackColor=Style.Surface;
            }

            var inputs = new TableLayoutPanel { Dock = DockStyle.Top, Height = kind=="Design" ? 183 : 145, ColumnCount = 2, Padding = new Padding(14) };
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            AddInput(inputs, kind=="Design" ? "Project name" : "Project / Purpose", title);
            if(kind=="Design") AddInput(inputs,"Category",category);
            AddInput(inputs, kind=="Design" ? "Description and requirements" : "Reason for request", purpose);
            AddInput(inputs, "Needed by", neededBy);

            var products = store.Board(role, "Products");
            if(kind=="Design") category.Items.AddRange(products.Rows.Cast<DataRow>().Select(r=>Style.TextOf(r,"Category")).Distinct().OrderBy(c=>c).ToArray());
            products.Columns.Add("Display", typeof(string));
            foreach (DataRow row in products.Rows)
                row["Display"] = Style.TextOf(row, "Sku") + " · " + Style.TextOf(row, "Name") + " " + Style.TextOf(row, "Variant");
            if(embedded) product.Width=355;
            product.DisplayMember = "Display";
            product.ValueMember = "Sku";
            product.DataSource = new DataView(products) { RowFilter = kind=="Restock" ? "" : "Archived = false" };

            lines.Columns.Add("Sku", typeof(string));
            lines.Columns.Add("Product", typeof(string));
            lines.Columns.Add("Quantity", typeof(int));
            lines.PrimaryKey = new[] { lines.Columns["Sku"] };
            neededBy.Value = DateTime.Today.AddDays(7);
            if (draft != null)
            {
                title.Text = Style.TextOf(draft, "Title");
                purpose.Text = Style.TextOf(draft, "Purpose");
                if(kind=="Design") category.Text=Style.TextOf(draft,"Category");
                neededBy.Value = duplicate ? DateTime.Today.AddDays(7) : (DateTime)draft["NeededBy"];
                foreach (DataRow line in store.Board(role, "Lines", Style.Number(draft,"Id")).Rows)
                    lines.Rows.Add(line["Sku"], Style.TextOf(line, "Name") + " " + Style.TextOf(line, "Variant"), line["Qty"]);
            }
            if(preselectedSku!=null)
            {
                product.SelectedValue=preselectedSku;
                if(product.SelectedItem!=null)
                {
                    title.Text="Restock " + preselectedSku;
                    AddLine();
                }
            }
            grid.DataSource = lines;
            var add = Style.Button(embedded ? "+ Add product" : "Add / update item");
            add.Click += (s, e) => AddLine();
            var remove = Style.Button("Remove item");
            remove.Click += (s, e) =>
            {
                if (grid.CurrentRow?.DataBoundItem is DataRowView row)
                    lines.Rows.Remove(row.Row);
            };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = embedded ? 102 : 53, Padding = new Padding(14, 7, 0, 0) };
            if(embedded)
            {
                var productsHeading=new Label { Text="Products Needed", AutoSize=true, Font=Style.Body };
                bar.Controls.Add(productsHeading);
                bar.SetFlowBreak(productsHeading,true);
            }
            bar.Controls.AddRange(new Control[] { product, quantity, add, remove });
            if(embedded) bar.SetFlowBreak(quantity,true);
            var draftButton = Style.Button("Save as draft");
            draftButton.Click += (s, e) => Save(false);
            var submit = Style.Button(embedded ? "Submit Request" : "Submit to Admin", true);
            submit.Click += (s, e) => Save(true);
            var cancel = Style.Button("Cancel");
            if(embedded) cancel.Click += (sender,e)=>ResetForm();
            else cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 78, Padding = new Padding(14, 2, 0, 0) };
            var hint = new Label
            {
                AutoSize = true, Margin = new Padding(2, 3, 0, 0),
                Text = kind == "Design" ? "Save the draft before adding artwork from the Design files action." : embedded ? "Choose a product and quantity, then click + Add product." : "Use Add / update item to include each quantity."
            };
            footer.Controls.Add(hint);
            footer.SetFlowBreak(hint, true);
            footer.Controls.AddRange(new Control[] { submit, draftButton, cancel });
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 0, 14, 4) };
            body.Controls.Add(grid);
            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(bar);
            Controls.Add(inputs);
            if(embedded) Controls.Add(new Label
            {
                Text="New Requisition", Dock=DockStyle.Top, Height=48, Font=Style.Heading,
                Padding=new Padding(14,12,0,0)
            });
        }

        private void ResetForm()
        {
            title.Clear();
            purpose.Clear();
            lines.Clear();
            quantity.Value=1;
            neededBy.Value=DateTime.Today.AddDays(7);
        }

        private static void AddInput(TableLayoutPanel panel, string label, Control control)
        {
            int row = panel.RowCount++;
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            control.Dock = DockStyle.Top;
            panel.Controls.Add(new Label { Text = label, AutoSize = true, Padding = new Padding(0, 5, 0, 0) }, 0, row);
            panel.Controls.Add(control, 1, row);
        }

        private void AddLine()
        {
            if (!(product.SelectedItem is DataRowView selected))
            {
                MessageBox.Show(this, "Register a product in Marketing → Project Designs first.");
                return;
            }
            string sku = (string)selected["Sku"];
            DataRow existing = lines.Rows.Find(sku);
            if (existing == null) lines.Rows.Add(sku, selected["Display"], (int)quantity.Value);
            else existing["Quantity"] = (int)quantity.Value;
        }

        private void Save(bool submit)
        {
            try
            {
                if (title.Text.Trim().Length == 0 || lines.Rows.Count == 0)
                    throw new InvalidOperationException("Enter a title and add at least one product.");
                var xml = new XElement("lines", lines.Rows.Cast<DataRow>().Select(row =>
                    new XElement("item", new XAttribute("sku", row["Sku"]), new XAttribute("qty", row["Quantity"]))));
                SavedId = Convert.ToInt32(store.Execute("SaveRequest", Arg("Role", role), Arg("Id", id),
                    Arg("Kind", kind), Arg("Title", title.Text.Trim()), Arg("Purpose", purpose.Text.Trim()),
                    Arg("NeededBy", neededBy.Value.Date), Xml("Lines", xml.ToString()), Arg("Submit", submit),
                    Arg("Category",kind=="Design" ? category.Text.Trim() : null)), CultureInfo.InvariantCulture);
                if(embeddedSaved==null) DialogResult = DialogResult.OK;
                else
                {
                    ResetForm();
                    embeddedSaved(SavedId);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
