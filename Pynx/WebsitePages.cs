using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static Pynx.MockStore;

namespace Pynx
{
    internal sealed partial class MainForm
    {
        private sealed class Section
        {
            public string Label { get; }
            public string Board { get; }
            public Func<DataRow, bool> Includes { get; }
            public string Columns { get; }
            public string Filter { get; }
            public Section(string label, string board, string columns, string filter = null, Func<DataRow, bool> includes = null)
            {
                Label = label;
                Board = board;
                Columns = columns;
                Filter = filter;
                Includes = includes ?? (_ => true);
            }
        }

        private sealed class PageLink
        {
            public string Key { get; }
            public string Caption { get; }
            public string Icon { get; }
            public Section[] Sections { get; }
            public PageLink(string key, string caption, string icon, Section[] sections)
            {
                Key = key;
                Caption = caption;
                Icon = icon;
                Sections = sections;
            }
            public override string ToString() { return Caption; }
        }

        private const string RequestColumns = "Id,Department,Materials,Title,Requested,CreatedAt,Stage,ReleaseStatus";
        private const string TrackingColumns = "Id,Title,Materials,Category,AdminApproval,InventoryCheck,PurchasingStatus";
        private const string HistoryColumns = "Id,CreatedAt,Materials,Title,Requested,Stage,Fulfillment,ReleaseStatus";
        private const string StockColumns = "Sku,Name,Variant,Category,OnHand,Unit,Minimum,StockStatus,Location";
        private const string PurchaseColumns = "Id,RequestId,Department,Sku,NeedQty,ExtraQty,Qty,Supplier,Cost,Expected,Stage,FinanceRemarks";
        private const string OrderColumns = "PurchaseOrder,Id,Supplier,Sku,Department,RequestId,Qty,Stocked,Cost,Payable,Expected,Stage";
        private const string DeliveryColumns = "Id,PurchaseOrder,Supplier,Sku,Qty,Expected,ReceivedOn,LogisticsCount,Received,Accepted,Stage,Delayed,Overdue";
        private const string IssueColumns = "DeliveryId,PurchaseOrder,Supplier,Sku,Qty,Remarks,Resolution,Amount,Settlement,Stage";
        private const string MovementColumns = "At,Id,Reason,Sku,Name,Qty,RequestId,DeliveryId";
        private const string ExpenseColumns = "Id,CreatedAt,Department,Description,PurchaseOrder,Amount,CashRefunds,NetPaid,PaidAt,PaymentReference";
        private const string BudgetColumns = "Department,Period,Allocation,Committed,Available,Utilization";
        private const string FinancialColumns = "Department,Period,Allocation,Committed,Available,Recorded,CashRefunds,NetPaid,Unpaid";
        private const string TimelineColumns = "At,RequestId,Department,Event,Details,Actor";
        private const string NoticeColumns = "At,RequestId,Department,Event,Details,IsRead";

        private static bool OnStage(DataRow row, params string[] stages) => stages.Contains(Stage(row));
        private static bool IsDesign(DataRow row) => Style.TextOf(row, "Kind") == "Design";
        private static bool Submitted(DataRow row) => Stage(row) != "Draft";
        private static bool OpenRequest(DataRow row) => !OnStage(row, "Rejected", "Completed");
        private static bool WorkingRequest(DataRow row) => OnStage(row,"Inventory Review","In Progress");
        private static bool ActiveProduct(DataRow row) => !(bool)row["Archived"];
        private static bool LowProduct(DataRow row) => ActiveProduct(row) && Style.Number(row,"Minimum") >= Style.Number(row,"OnHand");
        private static bool Incoming(DataRow row) => OnStage(row,"Supplier Pending","In Transit");
        private static bool Ordered(DataRow row) => !row.IsNull("PurchaseOrder");
        private static bool FinanceApproved(DataRow row) => OnStage(row,"PO Ready","Ordered","Closed");

        private void LoadNavigation()
        {
            navigation.Items.Clear();
            if (role != "Supplier") Link("Home", "Dashboard", "▦");
            switch (role)
            {
                case "Admin":
                    Link("Requisition","Requisition","☰", Reqs("For Approval",r=>!IsDesign(r)&&OnStage(r,"Admin Review")),
                        Reqs("In Progress",r=>!IsDesign(r)&&WorkingRequest(r)), Reqs("Completed",r=>!IsDesign(r)&&OnStage(r,"Completed")),
                        Reqs("Rejected",r=>!IsDesign(r)&&OnStage(r,"Rejected")));
                    Link("Designs","Project Designs","✎", new Section("All projects","Requests",TrackingColumns,"Category",r=>IsDesign(r)&&Submitted(r)));
                    Link("Inventory","Inventory","▤", Products("Stock levels"), Movements("Stock movement records"));
                    Link("Purchasing","Purchasing","◇", Purchases("Purchase requests"), Orders("Purchase orders"));
                    Link("Delivery","Delivery","▷", Deliveries("Deliveries"), Issues("Issue reports"));
                    Link("Users","User Management","◉",new Section("Accounts","Users","Username,Department,Role","Department"));
                    Link("Finance","Finance","₱", Budgets("Budget monitoring"), Expenses("Expenses"), Orders("Purchase orders"),
                        new Section("Financial overview","FinancialReport",FinancialColumns,"Department"));
                    Link("Documents","Receipts & Documents","▭",new Section("Documents","Documents",
                        "DocumentNumber,DocumentType,RequestId,Description,Reference,Date,Status","DocumentType"));
                    Link("Reports","Reports","≡", Reqs("Requisition Reports",Submitted), Movements("Inventory Reports"),
                        Orders("Purchasing Reports"),Deliveries("Delivery Reports"),new Section("Approval Activity","Timeline",TimelineColumns,
                        "Department",r=>Style.TextOf(r,"Department")=="Admin"));
                    break;
                case "Marketing":
                    Link("Requisition","Requisition","☰",new Section("Open Requests","Requests",RequestColumns,
                        "Stage",r=>!IsDesign(r)&&OpenRequest(r)),new Section("Project Design Requests","Requests",TrackingColumns,"Category",IsDesign));
                    Link("Designs","Project Designs","✎", new Section("All statuses","Requests",TrackingColumns,"Category",IsDesign),
                        new Section("Ongoing","Requests",TrackingColumns,"Category",r=>IsDesign(r)&&OnStage(r,"Draft","Admin Review")),
                        new Section("Approved","Requests",TrackingColumns,"Category",r=>IsDesign(r)&&WorkingRequest(r)),
                        new Section("Completed","Requests",TrackingColumns,"Category",r=>IsDesign(r)&&OnStage(r,"Completed")));
                    Link("Products","Products & Materials","▤", Products("Existing products"),
                        new Section("Ongoing new design products","DesignItems","Sku,Product,Variant,Category,Project,Requested,Available,Stage","Category"));
                    Link("History","Request History","◷", new Section("Requisition History","Requests",HistoryColumns,"Stage",r=>!IsDesign(r)&&Submitted(r)),
                        new Section("New Design Purchases","DesignPurchases",OrderColumns,"Stage",Ordered));
                    Link("Notifications","Notifications","♧",new Section("All","Notifications",NoticeColumns,"Department"),
                        new Section("Unread","Notifications",NoticeColumns,"Department",r=>!(bool)r["IsRead"]),
                        new Section("Requisition","Notifications",NoticeColumns,"Department",r=>Style.TextOf(r,"Kind")=="Department"),
                        new Section("Purchasing","Notifications",NoticeColumns,"Department",r=>Style.TextOf(r,"Department")=="Procurement"),
                        new Section("Stock","Notifications",NoticeColumns,"Department",r=>Style.TextOf(r,"Department")=="Inventory"));
                    break;
                case "Inventory":
                    Link("Requisition","Requisition","☰",Reqs("To Review",r=>OnStage(r,"Inventory Review")),Reqs("In Progress",WorkingRequest),
                        Reqs("Completed",r=>OnStage(r,"Completed")),Reqs("Declined",r=>OnStage(r,"Rejected")),Reqs("Restock requests",r=>Style.TextOf(r,"Kind")=="Restock"));
                    Link("Products","Products","▤", Products("Products"),Products("Archived Products",r=>!ActiveProduct(r)));
                    Link("Purchases","Purchasing & Deliveries","▷",Purchases("Purchase status"),Deliveries("Received deliveries",r=>!Incoming(r)));
                    Link("Reports","Inventory Reports","▥",Products("Stock Summary"),Movements("Incoming Stock",r=>Style.Number(r,"Qty")>0),
                        Movements("Outgoing Stock",r=>Style.Number(r,"Qty")<0),Products("Low & Out of Stock",LowProduct),Movements("Movement Summary"));
                    break;
                case "Procurement":
                    Link("PurchaseRequests","Purchase Requests","▤", Purchases("To Prepare",r=>OnStage(r,"Prepare PR")),
                        Purchases("Awaiting Finance",r=>OnStage(r,"Finance Review")),Purchases("Ready to Order",r=>OnStage(r,"PO Ready")),
                        Purchases("Needs Revision",r=>OnStage(r,"Needs Revision")),Purchases("History",Ordered));
                    Link("Orders","Purchase Orders","▥",Orders("Purchase Orders"));
                    Link("StockReference","Stock Reference","▣",Products("Stock Reference"));
                    Link("Suppliers","Suppliers","▤",new Section("Suppliers","Suppliers","Id,Name,Contact,Active","Active"));
                    Link("Delivery","Delivery Tracking","▧",Deliveries("Incoming Deliveries",Incoming),Issues("Discrepancies"),
                        Deliveries("History",r=>!Incoming(r)));
                    break;
                case "Finance":
                    Link("Approvals","Budget Approvals","✓",Purchases("Waiting for approval",r=>OnStage(r,"Finance Review")),
                        Purchases("Approved",FinanceApproved),Purchases("Rejected",r=>OnStage(r,"Needs Revision")),
                        Purchases("All",r=>!OnStage(r,"Prepare PR")));
                    Link("Budgets","Budget Monitoring","◔",Budgets("Department budgets"));
                    Link("Expenses","Expense Management","☰",Expenses("Expenses"),new Section("Refunds & Adjustments","Discrepancies",IssueColumns,
                         "Settlement",r=>OnStage(r,"Finance Review","Resolved")&&Style.TextOf(r,"Resolution")!="Replacement"));
                    Link("Costs","Purchasing Costs","◇",Orders("Purchase orders"),Purchases("Purchase requests"));
                    Link("Reports","Financial Reports","≡",Expenses("Monthly expense report"),new Section("Department budget report",
                        "FinancialReport",FinancialColumns,"Department"),new Section("Supplier purchases report","Purchases",OrderColumns,"Supplier",Ordered));
                    break;
                case "Logistics":
                    Link("Delivery","Delivery","▷",Deliveries("Incoming Deliveries",Incoming),
                        Deliveries("Awaiting Inspection",r=>OnStage(r,"Received")),Issues("Delivery Issues"),
                        Deliveries("Delivery History",r=>OnStage(r,"With Issues","Ready to Stock","Stocked")),Deliveries("Reports"));
                    break;
                case "Supplier":
                    Link("Delivery","Delivery","▷",Deliveries("Incoming Deliveries",Incoming),Issues("Discrepancies"),
                        Deliveries("Delivery History",r=>!Incoming(r)));
                    break;
            }
            navigation.SelectedIndex = 0;
        }

        private static Section Reqs(string name, Func<DataRow,bool> includes) => new Section(name,"Requests",RequestColumns,"Department",includes);
        private static Section Products(string name, Func<DataRow,bool> includes = null) => new Section(name,"Products",StockColumns,"Category",includes ?? ActiveProduct);
        private static Section Movements(string name, Func<DataRow,bool> includes = null) => new Section(name,"Movements",MovementColumns,"Reason",includes);
        private static Section Purchases(string name, Func<DataRow,bool> includes = null) => new Section(name,"Purchases",PurchaseColumns,"Stage",includes);
        private static Section Orders(string name) => new Section(name,"Purchases",OrderColumns,"Supplier",Ordered);
        private static Section Deliveries(string name,Func<DataRow,bool> includes = null) => new Section(name,"Deliveries",DeliveryColumns,"Stage",includes);
        private static Section Issues(string name) => new Section(name,"Discrepancies",IssueColumns,"Stage");
        private static Section Budgets(string name) => new Section(name,"Budgets",BudgetColumns,"Department");
        private static Section Expenses(string name) => new Section(name,"Expenses",ExpenseColumns,"Payment");

        private void Link(string key, string caption, string icon, params Section[] sections)
        {
            navigation.Items.Add(new PageLink(key, caption, icon, sections));
        }

        private bool UsesProjectCards => activeLink?.Key == "Designs";

        private void ProjectCards(DataTable data)
        {
            foreach (Control control in gallery.Controls.Cast<Control>().ToArray()) control.Dispose();
            gallery.SuspendLayout();
            var rows = data.Rows.Cast<DataRow>().ToArray();
            if (projectOffset >= rows.Length) projectOffset = 0;
            selectedProject = rows.Skip(projectOffset).FirstOrDefault();
            foreach (var project in rows.Skip(projectOffset).Take(12))
            {
                var card = new Panel { Width = 254, Height = 216, Margin = new Padding(2, 2, 13, 13), BackColor = Style.Surface };
                int id = Style.Number(project,"Id");
                var preview = new PictureBox { Height = 108, Dock = DockStyle.Top, BackColor = Style.Pale, SizeMode = PictureBoxSizeMode.Zoom, Cursor = Cursors.Hand };
                if (Style.Number(project,"DesignFiles") > 0)
                {
                    var bytes = store.Execute("DesignCover", Arg("Role",role), Arg("RequestId",id)) as byte[];
                    if (bytes != null)
                    {
                        try
                        {
                            using (var stream = new MemoryStream(bytes))
                            using (var image = Image.FromStream(stream)) preview.Image = new Bitmap(image);
                        }
                        catch (ArgumentException) { }
                    }
                }
                preview.Disposed += (sender,e)=>preview.Image?.Dispose();
                var body = new Label
                {
                    Dock = DockStyle.Fill, Padding = new Padding(10,6,7,0), AutoEllipsis = true,
                    Text = Style.TextOf(project,"Title") + Environment.NewLine + "REQ-" + id +
                        "   ·   " + Stage(project) + "   ·   " + Style.TextOf(project,"Category")
                };
                var select = Style.Button("Select project");
                select.Dock = DockStyle.Bottom;
                select.Click += (sender,e)=>SelectProject(project);
                preview.Click += (sender,e)=>SelectProject(project);
                body.DoubleClick += (sender,e)=>Try(()=>RequestDetails(project));
                card.Controls.Add(body);
                card.Controls.Add(select);
                card.Controls.Add(preview);
                gallery.Controls.Add(card);
            }
            if (rows.Length == 0)
                gallery.Controls.Add(new Label { Text="No projects match these filters.", Width=390,Height=40, Padding=new Padding(8), ForeColor=Style.Muted });
            if (rows.Length > 12)
            {
                var pages = new FlowLayoutPanel { Width=310,Height=47 };
                var previous=Style.Button("Previous");
                var next=Style.Button("Next");
                previous.Enabled=projectOffset>0;
                next.Enabled=projectOffset+12<rows.Length;
                previous.Click+=(sender,e)=>Try(()=>{projectOffset-=12;ProjectCards(data);DrawActions();});
                next.Click+=(sender,e)=>Try(()=>{projectOffset+=12;ProjectCards(data);DrawActions();});
                pages.Controls.AddRange(new Control[]{previous,next});
                gallery.Controls.Add(pages);
            }
            gallery.ResumeLayout();
            if (selectedProject != null) SelectProject(selectedProject);
        }

        private void SelectProject(DataRow project)
        {
            selectedProject = project;
            summary.Text = RequestCaption(project);
            if (!loading) DrawActions();
        }

        private void OpenWorkspacePage(string key, string tab = null)
        {
            var link = navigation.Items.Cast<PageLink>().FirstOrDefault(x=>x.Key==key);
            if (link == null) return;
            navigation.SelectedItem=link;
            if (tab != null)
            {
                int index=Array.FindIndex(link.Sections,x=>x.Label==tab);
                if(index>=0) sectionTabs.SelectedIndex=index;
            }
        }
    }
}
