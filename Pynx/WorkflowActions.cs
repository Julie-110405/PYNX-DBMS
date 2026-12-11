using System;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;
using static Pynx.MockStore;

namespace Pynx
{
    internal sealed partial class MainForm
    {
        private void DrawActions()
        {
            ClearButtons(actions);
            DataRow row = Current;
            switch (page)
            {
                case "Requests":
                    if (role == "Marketing" && activeLink.Key == "Designs")
                    {
                        AddAction("+ New Project", () => OpenRequestEditor("Design"), true);
                        AddAction("Register a design product", () => EditProduct(null));
                    }
                    if (role == "Logistics" && activeLink.Key=="LogisticsRequests")
                        AddAction("+ New Requisition", () => OpenRequestEditor("Department"),true);
                    if (role == "Inventory" && activeLink.Key=="Requisition")
                        AddAction("Request purchasing / restock", () => OpenRequestEditor("Restock"), true);
                    if (row != null) RequestButtons(row);
                    break;
                case "Products":
                    if (row != null && role=="Inventory" && activeLink.Key=="Products")
                    {
                        if(!(bool)row["Archived"]) AddAction("Edit product", () => EditProduct(row));
                        if((bool)row["Archived"] || LowProduct(row))
                            AddAction("Request Purchasing",()=>OpenRequestEditor("Restock", sku:(string)row["Sku"]),true);
                        if (!(bool)row["Archived"] && Style.Number(row, "OnHand") == 0)
                        {
                            AddAction("Post opening stock", () => OpeningStock(row));
                            AddAction("Archive",()=>ArchiveInventoryProduct(row));
                        }
                    }
                    break;
                case "Purchases":
                    if (row == null) break;
                    if (role == "Procurement" && activeLink.Key=="PurchaseRequests" && (Stage(row) == "Prepare PR" || Stage(row) == "Needs Revision"))
                        AddAction(Stage(row) == "Needs Revision" ? "Revise PR" : "Prepare PR", () => PreparePurchase(row), true);
                    if (role == "Procurement" && activeLink.Key=="PurchaseRequests" && Stage(row) == "PO Ready")
                        AddAction("Issue purchase order", () => IssuePurchase(row), true);
                    if (role == "Finance" && activeLink.Key=="Approvals" && Stage(row) == "Finance Review")
                    {
                        AddAction("Approve budget", () => FinanceReview(row, true), true);
                        AddAction("Return for revision", () => FinanceReview(row, false));
                    }
                    
                    break;
                case "Suppliers":
                    if (role == "Procurement")
                    {
                        AddAction("Add supplier", () => EditSupplier(null), true);
                        if (row != null) AddAction("Edit supplier", () => EditSupplier(row));
                    }
                    break;
                case "Deliveries":
                    if (row != null && activeLink.Key!="Reports" && section.Label!="Reports") DeliveryButtons(row);
                    break;
                case "Discrepancies":
                    if (row != null) DiscrepancyButtons(row);
                    break;
                case "Budgets":
                    if (role == "Finance" && activeLink.Key=="Budgets") AddAction("Set budget allocation", () => SetBudget(row), true);
                    break;
                case "Notifications":
                    AddAction("Mark all read", () => UpdateNotice("Read All"));
                    AddAction("Design notification preference", DesignNoticePreference);
                    if (row != null)
                    {
                        AddAction((bool)row["IsRead"] ? "Mark unread" : "Mark read",
                            () => UpdateNotice((bool)row["IsRead"] ? "Unread" : "Read", (long)row["Id"]));
                        AddAction("Dismiss notification", () => UpdateNotice("Dismiss", (long)row["Id"]));
                    }
                    break;
                case "Expenses":
                    if (role == "Finance")
                    {
                        if(activeLink.Key=="Expenses")
                        {
                            AddAction("Add expense", ManualExpense, true);
                            AddAction("Record PO expense", SelectPurchaseExpense);
                        }
                        if (activeLink.Key=="Expenses" && row != null && row.IsNull("PaidAt")) AddAction("Mark as paid", () => Pay(row), true);
                    }
                    break;
            }
        }

        private void AddAction(string caption, Action action, bool primary = false)
        {
            var button = Style.Button(caption, primary);
            button.Click += (s, e) => Try(action);
            actions.Controls.Add(button);
        }

        private void RequestButtons(DataRow row)
        {
            string stage = Stage(row);
            string kind = Style.TextOf(row, "Kind");
            int id = Style.Number(row, "Id");
            if (stage == "Draft" && Style.TextOf(row, "Department") == role)
            {
                AddAction("Edit draft", () => OpenRequestEditor(kind, row));
                AddAction("Delete draft", () =>
                {
                    if (Confirm("Permanently delete this draft and its attachments?"))
                    {
                        store.Execute("DeleteDraft", Arg("Role", role), Arg("Id", id));
                        Done("Draft deleted.");
                    }
                });
            }
            if (role=="Marketing" && stage=="Rejected" && Style.TextOf(row,"Department")==role)
                AddAction("Revise & resubmit",()=>OpenRequestEditor(kind,row,duplicate:true),true);
            if (role == "Admin" && stage == "Admin Review")
            {
                AddAction("Approve request", () => DecideRequest(row, true), true);
                AddAction("Reject request", () => DecideRequest(row, false));
            }
            if (role == "Inventory" && stage == "Inventory Review")
                AddAction(kind == "Design" ? "Check stock and forward shortages" : "Release stock and forward shortages",
                    () => InventoryReview(row), true);
            if (kind == "Design" && new[] { "Marketing", "Admin", "Inventory" }.Contains(role))
                AddAction("Design files", () => DesignFiles(row));
            AddAction(stage == "In Progress" && kind == "Department" ? "Items, release and receipt" :
                kind=="Design" ? "Open project" : "View request",
                () => RequestDetails(row));
        }

        private bool Confirm(string prompt)
        {
            return MessageBox.Show(this, prompt, "PYNX", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void OpenRequestEditor(string kind, DataRow draft = null, string sku = null, bool duplicate = false)
        {
            using (var editor = new RequestEditor(store, role, kind, draft, preselectedSku:sku, duplicate:duplicate))
                if (editor.ShowDialog(this) == DialogResult.OK) Done("Request REQ-" + editor.SavedId + " saved.");
        }

        private void DecideRequest(DataRow row, bool approve)
        {
            using (var editor = new Editor(approve ? "Approve request" : "Reject request",
                approve ? "Approve" : "Reject", RequestCaption(row)))
            {
                var notes = editor.TextField(approve ? "Remarks" : "Required reason", "", 1000, true);
                if (editor.Run(this, () => store.Execute("DecideRequest", Arg("Id", row["Id"]),
                    Arg("Approve", approve), Arg("Notes", notes.Text.Trim()))))
                    Done(approve ? "Request approved." : "Request rejected.");
            }
        }

        private static string RequestCaption(DataRow row)
        {
            return "REQ-" + row["Id"] + " · " + row["Title"] + " · " + row["Stage"];
        }

        private void InventoryReview(DataRow row)
        {
            var lines = store.Board(role, "Lines", Style.Number(row, "Id"));
            var extras = new System.Collections.Generic.Dictionary<int, NumericUpDown>();
            using (var editor = new Editor("Inventory review", "Confirm review", RequestCaption(row) +
                "\nThe minimum is a low-stock alert. Shortages go to Procurement."))
            {
                foreach (DataRow line in lines.Rows)
                {
                    int available = Style.Number(line, "OnHand");
                    int ordered = Style.Number(line, "Qty");
                    editor.Add(Style.TextOf(line, "Sku"),
                        new Label { Text = string.Format("{0} requested · {1} on hand · {2} shortage", ordered, available,
                            Math.Max(0, ordered - available)), AutoSize = true });
                    if (ordered > available)
                        extras.Add(Style.Number(line, "Id"), editor.Quantity("Extra units to purchase"));
                }
                var notes = editor.TextField("Inventory notes", "", 1000, true);
                if (editor.Run(this, () =>
                {
                    var xml = new XElement("lines", extras.Select(x => new XElement("extra",
                        new XAttribute("id", x.Key), new XAttribute("qty", (int)x.Value.Value))));
                    store.Execute("ReviewInventory", Arg("Id", row["Id"]), Xml("Extras", xml.ToString()), Arg("Notes", notes.Text.Trim()));
                })) Done("Inventory review posted.");
            }
        }

        private void RequestDetails(DataRow request)
        {
            int id = Style.Number(request, "Id");
            bool activeDepartment = Style.TextOf(request, "Kind") == "Department" && Stage(request) == "In Progress";
            using (var form = new Form
            {
                Text = RequestCaption(request), Font = Style.Body, ClientSize = new Size(920, 530),
                StartPosition = FormStartPosition.CenterParent, BackColor = Style.Canvas
            })
            {
                var items = Style.Grid();
                var events = Style.Grid();
                var tabs = new TabControl { Dock = DockStyle.Fill };
                var lineTab = new TabPage("Items");
                var eventTab = new TabPage("Timeline");
                lineTab.Controls.Add(items);
                eventTab.Controls.Add(events);
                tabs.TabPages.AddRange(new[] { lineTab, eventTab });
                var header = new Label
                {
                    Text = RequestCaption(request) + Environment.NewLine + Style.TextOf(request, "Purpose"),
                    Dock = DockStyle.Top, Height = 62, Padding = new Padding(10), AutoEllipsis = true
                };
                var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 55, Padding = new Padding(10, 7, 0, 0) };
                var close = Style.Button("Close");
                close.DialogResult = DialogResult.OK;
                buttons.Controls.Add(close);
                form.Controls.Add(tabs);
                form.Controls.Add(buttons);
                form.Controls.Add(header);

                bool changed = false;
                Action reload = () =>
                {
                    items.DataSource = store.Board(role, "Lines", id);
                    events.DataSource = store.Board(role, "Timeline", id);
                    GridLabels(items);
                    GridLabels(events);
                };
                Action<string> itemAction = command =>
                {
                    try
                    {
                        if (!(items.CurrentRow?.DataBoundItem is DataRowView line))
                            throw new InvalidOperationException("Select an item first.");
                        int extra = 0;
                        if (command == "Reorder")
                        {
                            using (var editor = new Editor("Purchase remaining shortage", "Queue purchase", Style.TextOf(line.Row, "Sku")))
                            {
                                var quantity = editor.Quantity("Extra stock to buy");
                                if (!editor.Run(form, () => extra = (int)quantity.Value)) return;
                            }
                        }
                        else if (MessageBox.Show(form, command == "Confirm" ? "Confirm receipt of all currently released units for this line?"
                            : "Release available stock against this line's remaining quantity?",
                            "PYNX", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                            return;

                        store.Execute("DepartmentAction", Arg("Role", role), Arg("LineId", line["Id"]),
                            Arg("Action", command), Arg("Extra", extra));
                        changed = true;
                        reload();
                    }
                    catch (Exception ex) { MessageBox.Show(form, ex.Message, "PYNX", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                };
                if (activeDepartment && role == "Inventory")
                {
                    DialogButton(buttons, "Release available units", () => itemAction("Release"));
                    DialogButton(buttons, "Purchase remaining shortage", () => itemAction("Reorder"));
                }
                if (activeDepartment && role == Style.TextOf(request, "Department"))
                    DialogButton(buttons, "Confirm receipt for selected item", () => itemAction("Confirm"));
                reload();
                form.ShowDialog(this);
                if (changed) Done("Requisition updated.");
            }
        }

        private static void DialogButton(FlowLayoutPanel panel, string caption, Action action)
        {
            var button = Style.Button(caption);
            button.Click += (s, e) => action();
            panel.Controls.Add(button);
        }

        private void DesignFiles(DataRow row)
        {
            int requestId = Style.Number(row, "Id");
            using (var dialog = new Form
            {
                Text = "Design files · REQ-" + requestId, Font = Style.Body, StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(740, 400), BackColor = Style.Canvas
            })
            {
                var list = Style.Grid();
                var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(10, 6, 0, 0) };
                dialog.Controls.Add(list);
                dialog.Controls.Add(buttons);
                Action reload = () =>
                {
                    list.DataSource = store.Read("DesignAttachment", Arg("RequestId", requestId));
                    list.Columns["Content"].Visible = false;
                };
                Func<int> selectedId = () =>
                {
                    if (!(list.CurrentRow?.DataBoundItem is DataRowView file)) throw new InvalidOperationException("Select a file.");
                    return (int)file["Id"];
                };
                Action<Action> run = work =>
                {
                    try { work(); }
                    catch (Exception ex) { MessageBox.Show(dialog, ex.Message, "Design files", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                };
                DialogButton(buttons, "Save a copy", () => run(() =>
                {
                    var data = store.Read("DesignAttachment", Arg("RequestId", requestId), Arg("FileId", selectedId()));
                    if (data.Rows.Count == 0) throw new InvalidOperationException("The file is no longer available.");
                    var file = data.Rows[0];
                    using (var save = new SaveFileDialog { FileName = Path.GetFileName((string)file["Name"]) })
                        if (save.ShowDialog(dialog) == DialogResult.OK) File.WriteAllBytes(save.FileName, (byte[])file["Content"]);
                }));
                if (role == "Marketing" && Stage(row) == "Draft")
                {
                    DialogButton(buttons, "Attach file", () => run(() =>
                    {
                        using (var open = new OpenFileDialog { Filter = "Design files|*.jpg;*.jpeg;*.png;*.pdf;*.webp|All files|*.*" })
                        {
                            if (open.ShowDialog(dialog) != DialogResult.OK) return;
                            if (new FileInfo(open.FileName).Length > 10485760)
                                throw new InvalidOperationException("Maximum file size is 10 MB.");
                            store.Execute("DesignAttachment", Arg("RequestId", requestId), Arg("Name", Path.GetFileName(open.FileName)),
                                Arg("Content", File.ReadAllBytes(open.FileName)));
                            reload();
                        }
                    }));
                    DialogButton(buttons, "Remove attachment", () => run(() =>
                    {
                        if (!Confirm("Remove the selected attachment from the draft?")) return;
                        store.Execute("DesignAttachment", Arg("RequestId", requestId), Arg("FileId", selectedId()), Arg("Remove", true));
                        reload();
                    }));
                }
                reload();
                dialog.ShowDialog(this);
            }
        }

        private void EditProduct(DataRow row)
        {
            bool canName = role == "Marketing";
            using (var editor = new Editor(row == null ? "New product SKU" : "Edit product", "Save",
                "Use one SKU per product variant. On-hand stock is recorded through Inventory."))
            {
                Func<string, string> previous = name => row == null ? "" : Style.TextOf(row, name);
                var sku = editor.TextField("SKU", previous("Sku"), 40);
                sku.ReadOnly = row != null;
                var nameField = editor.TextField("Product name", previous("Name"), 120);
                var category = editor.TextField("Category", previous("Category"), 80);
                var variant = editor.TextField("Variant", previous("Variant"), 80);
                var unit = editor.TextField("Unit", row == null ? "pcs" : previous("Unit"), 30);
                nameField.ReadOnly = category.ReadOnly = variant.ReadOnly = unit.ReadOnly = !canName;
                var location = editor.TextField("Stock location", previous("Location"), 80);
                var minimum = editor.Quantity("Minimum stock level", row == null ? 0 : Style.Number(row, "Minimum"));
                if (editor.Run(this, () => SaveProduct(sku.Text, nameField.Text, category.Text, variant.Text, unit.Text,
                    location.Text, (int)minimum.Value, null))) Done("Catalog updated.");
            }
        }

        private void SaveProduct(string sku, string name, string category, string variant, string unit, string location,
            int minimum, bool? archive)
        {
            store.Execute("SaveProduct", Arg("Role", role), Arg("Sku", sku.Trim()), Arg("Name", name.Trim()),
                Arg("Category", category.Trim()), Arg("Variant", variant.Trim()), Arg("Unit", unit.Trim()),
                Arg("Location", location.Trim()), Arg("Minimum", minimum), Arg("Archive", archive));
        }

        private void ArchiveInventoryProduct(DataRow row)
        {
            if (!Confirm("Archive " + row["Sku"] + "?")) return;
            store.Execute("ArchiveInventoryProduct",Arg("Sku",row["Sku"]));
            Done("Product archived.");
        }

        private void OpeningStock(DataRow row)
        {
            using (var editor = new Editor("Post opening stock", "Post opening stock", Style.TextOf(row, "Sku")))
            {
                var qty = editor.Quantity("Counted units", 1, 1);
                var notes = editor.TextField("Count reference", "", 1000);
                if (editor.Run(this, () => store.Execute("OpeningStock", Arg("Sku", row["Sku"]), Arg("Qty", (int)qty.Value),
                    Arg("Notes", notes.Text.Trim())))) Done("Opening stock posted.");
            }
        }

        private void EditSupplier(DataRow row)
        {
            using (var editor = new Editor(row == null ? "Add supplier" : "Edit supplier", "Save supplier"))
            {
                var name = editor.TextField("Supplier name", row == null ? "" : Style.TextOf(row, "Name"), 120);
                var contact = editor.TextField("Contact", row == null ? "" : Style.TextOf(row, "Contact"));
                var active = new CheckBox { Checked = row == null || (bool)row["Active"], Text = "Available for future orders", AutoSize = true };
                editor.Add("Active", active);
                if (editor.Run(this, () => store.Execute("SaveSupplier", Arg("Id", row == null ? 0 : row["Id"]),
                    Arg("Name", name.Text.Trim()), Arg("Contact", contact.Text.Trim()), Arg("Active", active.Checked))))
                    Done("Supplier saved.");
            }
        }

        private void PreparePurchase(DataRow row)
        {
            var suppliers = store.Board(role, "Suppliers");
            using (var editor = new Editor("Prepare purchase request", "Save purchase request",
                "PR-" + row["Id"] + " · " + row["Sku"] + " · " + row["Qty"] + " units\n" + Style.TextOf(row, "FinanceRemarks")))
            {
                var supplier = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "Name", ValueMember = "Id" };
                supplier.DataSource = new DataView(suppliers) { RowFilter = "Active = true" };
                if (!row.IsNull("SupplierId")) supplier.SelectedValue = row["SupplierId"];
                editor.Add("Active supplier", supplier);
                var price = editor.Quantity("Unit price (PHP)", Style.Money(row, "UnitPrice"), 0.01m, 9999999999.99m, 2);
                var total = new Label { AutoSize = true };
                Action calculate = () => total.Text = (price.Value * Style.Number(row, "Qty")).ToString("C2", MoneyCulture);
                price.ValueChanged += (s, e) => calculate();
                calculate();
                editor.Add("Estimated total", total);
                var expected = editor.Date("Expected delivery", row.IsNull("Expected") ? DateTime.Today.AddDays(7) : (DateTime)row["Expected"]);
                var notes = editor.TextField("Quote reference / notes", Style.TextOf(row, "Quote"), 1000, true);
                var choice = editor.Choice("Next step", new[] { "Save draft", "Submit to Finance" });
                if (editor.Run(this, () =>
                {
                    if (supplier.SelectedValue == null) throw new InvalidOperationException("Add or activate a supplier first.");
                    Purchase(row, choice.SelectedIndex == 0 ? "Save" : "Submit", (int)supplier.SelectedValue,
                        price.Value, expected.Value.Date, null, notes.Text.Trim());
                })) Done("Purchase request saved.");
            }
        }

        private void FinanceReview(DataRow row, bool approve)
        {
            using (var editor = new Editor(approve ? "Approve purchase budget" : "Return purchase request",
                approve ? "Approve" : "Return", "PR-" + row["Id"] + " · " + row["Department"] + " · " + Style.Money(row, "Cost").ToString("C2", MoneyCulture)))
            {
                DateTimePicker period = approve ? editor.Date("Budget month", DateTime.Today) : null;
                var notes = editor.TextField(approve ? "Approval notes" : "Required revision reason", "", 1000, true);
                if (editor.Run(this, () => Purchase(row, approve ? "Approve" : "Return", period: period == null ?
                    (DateTime?)null : Editor.Month(period.Value), notes: notes.Text.Trim())))
                    Done(approve ? "Budget approved. Procurement can now issue the PO." : "Returned to Procurement for revision.");
            }
        }

        private void IssuePurchase(DataRow row)
        {
            if (!Confirm("Issue PO-" + row["Id"] + " to " + row["Supplier"] + " for " + row["Qty"] + " units?")) return;
            Purchase(row, "Order");
            Done("Purchase order issued and delivery created.");
        }

        private void Purchase(DataRow row, string command, int? supplier = null, decimal? price = null, DateTime? expected = null,
            DateTime? period = null, string notes = "")
        {
            store.Execute("PurchaseAction", Arg("Role", role), Arg("Id", row["Id"]), Arg("Action", command),
                Arg("SupplierId", supplier), Arg("UnitPrice", price), Arg("Expected", expected), Arg("Period", period), Arg("Notes", notes));
        }

        private void DeliveryButtons(DataRow row)
        {
            var stage = Stage(row);
            if ((role == "Supplier" || role == "Procurement") && stage == "Supplier Pending")
                AddAction("Record supplier dispatch", () => DeliveryEditor(row, "Dispatch"), true);
            if (role == "Logistics" && (stage == "Supplier Pending" || stage == "In Transit"))
            {
                AddAction("Reschedule delivery", () => DeliveryEditor(row, "Schedule"));
                AddAction("Record delay", () => DeliveryEditor(row, "Delay"));
            }
            if (role == "Logistics" && stage == "In Transit")
                AddAction("Receive shipment", () => DeliveryEditor(row, "Receive"), true);
            if (role == "Inventory" && stage == "Received")
                AddAction("Inspect delivery", () => DeliveryEditor(row, "Inspect"), true);
            if (role == "Inventory" && stage == "Ready to Stock")
                AddAction("Post stock-in", () =>
                {
                    if (!Confirm("Post " + row["Accepted"] + " accepted units from DL-" + row["Id"] + "?")) return;
                    Delivery(row, "Stock");
                    Done("Stock-in posted.");
                }, true);
        }

        private void DeliveryEditor(DataRow row, string command)
        {
            string caption;
            switch (command)
            {
                case "Dispatch": caption = "Record supplier dispatch"; break;
                case "Schedule": caption = "Reschedule delivery"; break;
                case "Delay": caption = "Record delivery delay"; break;
                case "Receive": caption = "Receive shipment"; break;
                default: caption = "Inspect delivery"; break;
            }
            using (var editor = new Editor(caption, caption, "DL-" + row["Id"] + " · " + row["Sku"] + " · " + row["Qty"] + " expected"))
            {
                var expected = command == "Receive" ? editor.Date("Date received", DateTime.Today) :
                    new[] { "Schedule", "Delay", "Dispatch" }.Contains(command) ?
                        editor.Date("Expected delivery", (DateTime)row["Expected"]) : null;
                int qty = Style.Number(row, "Qty");
                int suggested = command == "Inspect" && !row.IsNull("LogisticsCount") ? Style.Number(row, "LogisticsCount") : qty;
                var received = command == "Inspect" || command == "Receive" ?
                    editor.Quantity("Actual units received", suggested, 0, qty) : null;
                var damaged = command == "Inspect" ? editor.Quantity("Damaged units", 0, 0, qty) : null;
                var notes = command == "Schedule" ? null : editor.TextField(command == "Dispatch" ? "Dispatch reference" :
                    command == "Delay" ? "Delay reason" : "Notes",
                    command == "Inspect" ? Style.TextOf(row, "Notes") : "", command == "Dispatch" ? 150 : 1000, command != "Dispatch");
                if (editor.Run(this, () => Delivery(row, command, received == null ? (int?)null : (int)received.Value,
                    damaged == null ? (int?)null : (int)damaged.Value, expected?.Value.Date, notes?.Text.Trim() ?? "")))
                    Done("Delivery updated.");
            }
        }

        private void Delivery(DataRow row, string command, int? received = null, int? damaged = null, DateTime? expected = null, string notes = "")
        {
            store.Execute("DeliveryAction", Arg("Role", role), Arg("Id", row["Id"]), Arg("Action", command),
                Arg("Received", received), Arg("Damaged", damaged), Arg("Date", expected), Arg("Notes", notes));
        }

        private void DiscrepancyButtons(DataRow row)
        {
            string stage = Stage(row);
            if (role == "Procurement" && stage == "Procurement Review")
                AddAction("Propose resolution", () => ResolveIssue(row, "Propose"), true);
            if ((role == "Supplier" || role == "Procurement") && stage == "Supplier Review")
            {
                AddAction("Record supplier acceptance", () => ResolveIssue(row, "Accept"), true);
                AddAction("Record supplier return", () => ResolveIssue(row, "Return"));
            }
            if (role == "Finance" && stage == "Finance Review")
            {
                AddAction("Verify adjustment", () => ResolveIssue(row, "Verify"), true);
                AddAction("Return for correction", () => ResolveIssue(row, "Return"));
            }
        }

        private void ResolveIssue(DataRow row, string command)
        {
            string selected = Style.TextOf(row, "Resolution");
            using (var editor = new Editor("Delivery discrepancy", "Save " + command.ToLowerInvariant(),
                "DL-" + row["DeliveryId"] + " · " + row["Sku"] + " · " + row["Qty"] + " affected units · " + selected))
            {
                ComboBox resolution = command == "Propose" ? editor.Choice("Resolution", new[] { "Replacement", "Refund", "Credit note" }) : null;
                if (resolution != null && selected.Length > 0) resolution.SelectedItem = selected;
                var amount = command == "Propose" ? editor.Quantity("Adjustment amount (PHP)", Style.Money(row, "Amount"), 0, 99999999999999999.99m, 2) : null;
                if (resolution != null)
                {
                    Action toggle = () => amount.Enabled = resolution.SelectedIndex != 0;
                    resolution.SelectedIndexChanged += (s, e) => toggle();
                    toggle();
                }
                var settlement = command == "Verify" ? editor.Choice("Settlement", selected == "Credit note" ?
                    new[] { "Unpaid reduction" } : new[] { "Unpaid reduction", "Cash received" }) : null;
                if (command == "Verify")
                    editor.Add("Supplier amount", new Label { Text = Style.Money(row, "Amount").ToString("C2", MoneyCulture), AutoSize = true });
                var reference = command != "Propose" && !(command == "Return" && role == "Finance") ? editor.TextField("Evidence reference") : null;
                var expected = command == "Accept" && selected == "Replacement" ? editor.Date("Replacement arrival", DateTime.Today.AddDays(7)) : null;
                var notes = editor.TextField(command == "Return" ? "Return reason" : "Remarks", "", 1000, true);
                if (editor.Run(this, () => store.Execute("DiscrepancyAction", Arg("Role", role), Arg("DeliveryId", row["DeliveryId"]),
                    Arg("Action", command), Arg("Resolution", resolution?.SelectedItem), Arg("Amount", amount?.Value),
                    Arg("Settlement", settlement?.SelectedItem), Arg("Reference", reference?.Text.Trim()),
                    Arg("Expected", expected?.Value.Date), Arg("Notes", notes.Text.Trim())))) Done("Discrepancy updated.");
            }
        }

        private void SetBudget(DataRow row)
        {
            using (var editor = new Editor("Set monthly budget", "Save allocation"))
            {
                var dept = editor.Choice("Department", Departments);
                if (row != null) dept.SelectedItem = row["Department"];
                var period = editor.Date("Budget month", row == null ? DateTime.Today : (DateTime)row["Period"]);
                var amount = editor.Quantity("Allocation (PHP)", row == null ? 0 : Style.Money(row, "Allocation"),
                    0, 99999999999999999.99m, 2);
                var notes = editor.TextField("Allocation notes", "", 1000);
                if (editor.Run(this, () => store.Execute("SetBudget", Arg("Department", dept.SelectedItem),
                    Arg("Period", Editor.Month(period.Value)), Arg("Amount", amount.Value), Arg("Notes", notes.Text.Trim()))))
                    Done("Budget allocation saved.");
            }
        }

        private void ManualExpense()
        {
            using (var editor = new Editor("Add manual expense", "Record expense"))
            {
                var dept = editor.Choice("Department", Departments);
                var period = editor.Date("Budget month", DateTime.Today);
                var amount = editor.Quantity("Amount (PHP)", 0.01m, 0.01m, 99999999999999999.99m, 2);
                var text = editor.TextField("Description");
                if (editor.Run(this, () => store.Execute("ExpenseAction", Arg("Action", "Add Manual"),
                    Arg("Department", dept.SelectedItem), Arg("Period", Editor.Month(period.Value)),
                    Arg("Amount", amount.Value), Arg("Text", text.Text.Trim())))) Done("Expense recorded.");
            }
        }

        private void UpdateNotice(string command, long? id = null)
        {
            store.Execute("NoticeAction", Arg("Role", role), Arg("Action", command), Arg("Id", id));
            Done("Notifications updated.");
        }

        private void DesignNoticePreference()
        {
            using (var editor = new Editor("Design notifications", "Save preference"))
            {
                var choice = editor.Choice("Show design notifications", new[] { "Show", "Hide" });
                if (editor.Run(this, () => store.Execute("NoticeAction", Arg("Role", role),
                    Arg("Action", "Preference"), Arg("Enabled", choice.SelectedIndex == 0)))) Done("Notification preference saved.");
            }
        }

        private void SelectPurchaseExpense()
        {
            var data=ReadPage("Purchases");
            var eligible=data.Clone();
            eligible.Columns.Add("Display",typeof(string));
            foreach(DataRow row in data.Rows)
            {
                if(row.IsNull("PurchaseOrder") || !row.IsNull("ExpenseId")) continue;
                var copy=eligible.NewRow();
                copy.ItemArray=row.ItemArray;
                copy["Display"]=row["PurchaseOrder"]+" · "+row["Sku"]+" · "+Peso(Style.Money(row,"Payable"));
                eligible.Rows.Add(copy);
            }
            if(eligible.Rows.Count==0)
            {
                MessageBox.Show(this,"There are no issued purchase orders waiting for an expense.");
                return;
            }
            DataRow selected=null;
            using(var picker=new Editor("Record PO expense","Continue"))
            {
                var order=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DisplayMember="Display",DataSource=eligible};
                picker.Add("Purchase order",order);
                if(!picker.Run(this,()=>selected=((DataRowView)order.SelectedItem).Row)) return;
            }
            RecordExpense(selected);
        }

        private void RecordExpense(DataRow row)
        {
            using (var editor = new Editor("Record PO expense", "Record expense",
                row["PurchaseOrder"] + " · Payable " + Style.Money(row, "Payable").ToString("C2", MoneyCulture)))
            {
                var text = editor.TextField("Invoice / description", "", 130);
                if (editor.Run(this, () => store.Execute("ExpenseAction", Arg("Action", "Add PO"), Arg("Id", row["Id"]),
                    Arg("Text", text.Text.Trim())))) Done("PO expense recorded.");
            }
        }

        private void Pay(DataRow row)
        {
            using (var editor = new Editor("Mark expense as paid", "Mark as paid",
                "EXP-" + row["Id"] + " · " + Style.Money(row, "Amount").ToString("C2", MoneyCulture)))
            {
                var reference = editor.TextField("Payment reference");
                if (editor.Run(this, () => store.Execute("ExpenseAction", Arg("Action", "Pay"), Arg("Id", row["Id"]),
                    Arg("Text", reference.Text.Trim())))) Done("Payment recorded.");
            }
        }
    }
}
