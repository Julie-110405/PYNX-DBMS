using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Pynx
{
    internal sealed partial class MainForm
    {
        private DataTable ReadPage(string key)
        {
            DataTable data;
            switch(key)
            {
                case "Users": data=store.Read("WebsiteUsers"); break;
                case "DesignPurchases": data=store.Read("MarketingDesignPurchases"); break;
                case "DesignItems": data=store.Read("MarketingDesignItems"); break;
                default: data=store.Board(role,key); break;
            }
            if(key=="Expenses")
            {
                data.Columns.Add("Payment",typeof(string));
                foreach(DataRow row in data.Rows) row["Payment"]=row.IsNull("PaidAt")?"Unpaid":"Paid";
            }
            if(key=="Budgets" || key=="FinancialReport")
            {
                data.Columns.Add("Utilization",typeof(int));
                foreach(DataRow row in data.Rows)
                {
                    decimal allocated=Style.Money(row,"Allocation");
                    row["Utilization"]=allocated==0 ? 0 : (int)Math.Min(999,100*Style.Money(row,"Committed")/allocated);
                }
            }
            return data;
        }

        private sealed class Metric
        {
            public string Label, Value, Note, Destination, Tab;
        }

        private static Metric MetricOf(string label, object value, string note = "", string page = null, string tab = null)
        {
            return new Metric { Label=label,Value=Convert.ToString(value),Note=note,Destination=page,Tab=tab };
        }

        private void SetMetrics(params Metric[] items)
        {
            metrics.SuspendLayout();
            foreach (Control child in metrics.Controls.Cast<Control>().ToArray()) child.Dispose();
            metrics.ColumnStyles.Clear();
            metrics.ColumnCount=items.Length==0?1:items.Length;
            metrics.Visible=items.Length>0;
            for(int i=0;i<items.Length;i++)
            {
                var item=items[i];
                metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/items.Length));
                var card=new Panel{Dock=DockStyle.Fill,BackColor=Style.Surface,Margin=new Padding(0,0,11,0),Padding=new Padding(13,7,10,5)};
                var name=new Label{Text=item.Label,Dock=DockStyle.Top,Height=24,AutoEllipsis=true,ForeColor=Style.Muted};
                var value=new Label{Text=item.Value,Dock=DockStyle.Top,Height=38,Font=Style.Metric,ForeColor=Style.Ink,
                    AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
                var note=new Label{Text=item.Note,Dock=DockStyle.Fill,AutoEllipsis=true,ForeColor=Style.Muted};
                card.Controls.Add(note);
                card.Controls.Add(value);
                card.Controls.Add(name);
                if(item.Destination!=null)
                    foreach(var control in new Control[]{card,name,value,note})
                    {
                        control.Cursor=Cursors.Hand;
                        control.Click+=(s,e)=>OpenWorkspacePage(item.Destination,item.Tab);
                    }
                metrics.Controls.Add(card,i,0);
            }
            metrics.ResumeLayout();
        }

        private static string Peso(decimal value) => value.ToString("C2",MoneyCulture);
        private static decimal Sum(IEnumerable<DataRow> rows,string column) => rows.Sum(row=>Style.Money(row,column));
        private static DataRow[] Rows(DataTable table) => table.Rows.Cast<DataRow>().ToArray();

        private void BuildPageMetrics()
        {
            var rows=Rows(records);
            if (activeLink.Key=="Designs")
            {
                SetMetrics(MetricOf("Total Projects",rows.Count(IsDesign)),
                    MetricOf("Ongoing",rows.Count(r=>IsDesign(r)&&OnStage(r,"Admin Review","Draft"))),
                    MetricOf("Approved",rows.Count(r=>IsDesign(r)&&WorkingRequest(r))),
                    MetricOf(role=="Admin"?"Design Files":"Completed",role=="Admin"?rows.Where(IsDesign).Sum(r=>Style.Number(r,"DesignFiles")):
                        rows.Count(r=>IsDesign(r)&&OnStage(r,"Completed"))));
            }
            else if(activeLink.Key=="Requisition" && role=="Admin")
            {
                var requests=rows.Where(r=>!IsDesign(r)).ToArray();
                SetMetrics(MetricOf("For Approval",requests.Count(r=>OnStage(r,"Admin Review")),"Needs Admin decision","Requisition","For Approval"),
                    MetricOf("In Progress",requests.Count(WorkingRequest),"Approved or partially released","Requisition","In Progress"),
                    MetricOf("Completed",requests.Count(r=>OnStage(r,"Completed")),"All products released","Requisition","Completed"),
                    MetricOf("Rejected",requests.Count(r=>OnStage(r,"Rejected")),"Rejected requests","Requisition","Rejected"));
            }
            else if(page=="Products" && new[]{"Inventory","Products","StockReference"}.Contains(activeLink.Key))
            {
                var stock=rows.Where(ActiveProduct).ToArray();
                if(role=="Marketing")
                    SetMetrics(MetricOf("Existing Products",stock.Length),MetricOf("In Stock",stock.Count(r=>!LowProduct(r))),
                        MetricOf("Low / Out of Stock",stock.Count(LowProduct)),
                        MetricOf("New Design Products",ReadPage("DesignItems").Rows.Count,"","Products","Ongoing new design products"));
                else
                    SetMetrics(MetricOf("Total Items",stock.Length),MetricOf("In Stock",stock.Count(r=>!LowProduct(r))),
                        MetricOf("Low Stock",stock.Count(r=>LowProduct(r)&&Style.Number(r,"OnHand")>0)),
                        MetricOf("Out of Stock",stock.Count(r=>Style.Number(r,"OnHand")==0)));
            }
            else if(activeLink.Key=="PurchaseRequests" || activeLink.Key=="Approvals")
            {
                var waiting=rows.Where(r=>OnStage(r,"Finance Review")).ToArray();
                SetMetrics(MetricOf(role=="Finance"?"Waiting for Approval":"To Prepare",role=="Finance"?waiting.Length:rows.Count(r=>OnStage(r,"Prepare PR"))),
                    MetricOf(role=="Finance"?"Estimated Cost Waiting":"Awaiting Finance",role=="Finance"?Peso(Sum(waiting,"Cost")):waiting.Length.ToString()),
                    MetricOf(role=="Finance"?"Approved":"Ready to Order",rows.Count(r=>role=="Finance"?FinanceApproved(r):OnStage(r,"PO Ready"))),
                    MetricOf(role=="Finance"?"Rejected":"Needs Revision",rows.Count(r=>OnStage(r,"Needs Revision"))));
            }
            else if(activeLink.Key=="Purchases" && role=="Inventory" && page=="Purchases")
            {
                SetMetrics(MetricOf("Pending for purchase",rows.Count(r=>!Ordered(r))),
                    MetricOf("Purchasing",rows.Count(r=>OnStage(r,"Ordered"))),
                    MetricOf("Purchase completed",rows.Count(r=>OnStage(r,"Closed"))));
            }
            else if(activeLink.Key=="Users")
            {
                SetMetrics(MetricOf("Total Accounts",rows.Length),MetricOf("Admins",rows.Count(r=>Style.TextOf(r,"Department")=="Admin")),
                    MetricOf("Staff",rows.Count(r=>Style.TextOf(r,"Department")!="Admin")),
                    MetricOf("Departments",rows.Select(r=>r["Department"]).Distinct().Count()));
            }
            else if(activeLink.Key=="Delivery" && page=="Deliveries")
            {
                var issues=Rows(ReadPage("Discrepancies"));
                SetMetrics(MetricOf("Incoming Deliveries",rows.Count(Incoming)),MetricOf("Awaiting Inspection",rows.Count(r=>OnStage(r,"Received"))),
                    MetricOf("Delivery Issues",issues.Count(r=>!OnStage(r,"Resolved"))),MetricOf("Delivery History",rows.Count(r=>OnStage(r,"Stocked"))));
            }
            else SetMetrics();
        }

        private void BuildDashboard()
        {
            foreach(Control control in dashboard.Controls.Cast<Control>().ToArray()) control.Dispose();
            var panels=new TableLayoutPanel
            {
                Dock=DockStyle.Top, AutoSize=true, ColumnCount=2, BackColor=Style.Canvas,
                Padding=new Padding(0,2,0,8)
            };
            panels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,54));
            panels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));
            dashboard.Controls.Add(panels);
            var boards=new Dictionary<string,DataTable>();
            Func<string,DataRow[]> board=key=>
            {
                if(!boards.TryGetValue(key,out var table)) boards[key]=table=ReadPage(key);
                return Rows(table);
            };
            Action<string,DataRow[],string,string,string> panel=(label,data,columns,destination,tab)=>
                AddDashboardPanel(panels,label,data,columns,destination,tab);
            if (role=="Admin")
            {
                var requests=board("Requests").Where(Submitted).ToArray();
                var purchases=board("Purchases");
                var deliveries=board("Deliveries");
                SetMetrics(MetricOf("Total Requisitions",requests.Count(r=>!IsDesign(r))),
                    MetricOf("Pending Approvals",requests.Count(r=>OnStage(r,"Admin Review")),"Review approvals","Requisition"),
                    MetricOf("Active Purchase Orders",purchases.Count(r=>OnStage(r,"Ordered")),"","Purchasing","Purchase orders"),
                    MetricOf("Incoming Deliveries",deliveries.Count(Incoming),"","Delivery"));
                panel("Requisitions awaiting Admin approval", requests.Where(r=>!IsDesign(r)&&OnStage(r,"Admin Review")).ToArray(),
                    "Id,Department,Materials,CreatedAt,Stage","Requisition","For Approval");
                panel("Inventory summary",board("Products").Where(ActiveProduct).ToArray(),"Name,OnHand,Minimum,StockStatus","Inventory","Stock levels");
                panel("Recent transactions",board("Timeline"),"Event,Department,At,Details",null,null);
                panel("Delivery status",deliveries,"Id,Supplier,Stage,Expected","Delivery","Deliveries");
                panel("Notifications",board("Notifications"),"Event,Department,At",null,null);
            }
            else if(role=="Marketing")
            {
                var requests=board("Requests").Where(r=>!IsDesign(r)).ToArray();
                var projects=board("Requests").Where(IsDesign).ToArray();
                var notices=board("Notifications");
                SetMetrics(MetricOf("Pending Requests",requests.Count(r=>OnStage(r,"Admin Review")),"Awaiting Admin approval","Requisition"),
                    MetricOf("Approved Requests",requests.Count(WorkingRequest),"Ready for Inventory checking","Requisition"),
                    MetricOf("Rejected Requests",requests.Count(r=>OnStage(r,"Rejected")),"Needs attention","History"),
                    MetricOf("Completed Requests",requests.Count(r=>OnStage(r,"Completed")),"Products physically received","History"));
                panel("Requisition History",requests,"Id,Title,Requested,Stage","History","Requisition History");
                panel("Design Projects",projects,"Title,Category,Stage,DesignFiles","Designs","All statuses");
                panel("Notifications",notices,"Event,Department,IsRead","Notifications","All");
                panel("Recent Requisitions",requests.Where(Submitted).ToArray(),"Id,Materials,CreatedAt,Stage","History","Requisition History");
                panel("Latest Updates on Requested Materials",notices.Where(r=>Style.TextOf(r,"Kind")=="Department").ToArray(),
                    "RequestId,Department,Event,At","Notifications","Requisition");
            }
            else if(role=="Inventory")
            {
                var products=board("Products").Where(ActiveProduct).ToArray();
                var requests=board("Requests");
                var deliveries=board("Deliveries");
                SetMetrics(MetricOf("Requests to Review",requests.Count(r=>OnStage(r,"Inventory Review")),"","Requisition","To Review"),
                    MetricOf("Pending Fulfillment",requests.Count(r=>OnStage(r,"In Progress")),"","Requisition","In Progress"),
                    MetricOf("Deliveries to Inspect",deliveries.Count(r=>OnStage(r,"Received")),"","Purchases","Received deliveries"),
                    MetricOf("Low / Out of Stock",products.Count(LowProduct),"","Reports","Low & Out of Stock"));
                panel("Needs Your Attention",products.Where(LowProduct).ToArray(),"Name,OnHand,StockStatus","Reports","Low & Out of Stock");
                panel("Stock Overview",products,"Name,OnHand,Unit,Minimum","Products","Products");
                panel("Recent Inventory Activity",board("Movements"),MovementColumns,"Reports","Movement Summary");
                panel("Products",products,StockColumns,"Products","Products");
            }
            else if(role=="Procurement")
            {
                var purchases=board("Purchases");
                var finance=purchases.Where(r=>OnStage(r,"Finance Review")).ToArray();
                var ready=purchases.Where(r=>OnStage(r,"PO Ready")).ToArray();
                var deliveries=board("Deliveries");
                SetMetrics(MetricOf("To Prepare",purchases.Count(r=>OnStage(r,"Prepare PR")),"","PurchaseRequests","To Prepare"),
                    MetricOf("Awaiting Finance",finance.Length,"","PurchaseRequests","Awaiting Finance"),
                    MetricOf("Ready to Order",ready.Length,"","PurchaseRequests","Ready to Order"),
                    MetricOf("Needs Revision",purchases.Count(r=>OnStage(r,"Needs Revision")),"","PurchaseRequests","Needs Revision"));
                panel("Needs Your Attention",purchases.Where(r=>OnStage(r,"Prepare PR","PO Ready","Needs Revision")).ToArray(),
                    "Id,Sku,Qty,Stage","PurchaseRequests","To Prepare");
                panel("Purchasing Overview",MetricTable(("Awaiting Finance",Peso(Sum(finance,"Cost"))),("Ready to order",Peso(Sum(ready,"Cost"))),
                    ("Pending deliveries",deliveries.Count(Incoming).ToString()),("Open delivery issues",
                    board("Discrepancies").Count(r=>!OnStage(r,"Resolved")).ToString())),"Area,Value","Delivery","Discrepancies");
                panel("Recent Purchase Requests",purchases,"Id,Sku,Qty,Department,Stage","PurchaseRequests","History");
            }
            else if(role=="Finance")
            {
                var totals=board("FinancialReport").Where(r=>(DateTime)r["Period"]==Editor.Month(DateTime.Today)).ToArray();
                var expenses=board("Expenses");
                var purchases=board("Purchases");
                var waiting=purchases.Where(r=>OnStage(r,"Finance Review")).ToArray();
                var commitment=totals.Sum(r=>Math.Max(0,Style.Money(r,"Committed")-Style.Money(r,"Recorded")+Style.Money(r,"CashRefunds")));
                SetMetrics(MetricOf("Allocated Budget",Peso(Sum(totals,"Allocation")),"","Budgets"),
                    MetricOf("Recorded Expenses",Peso(Sum(totals,"Recorded")),"","Expenses","Expenses"),
                    MetricOf("Outstanding Commitments",Peso(commitment),"","Approvals"),
                    MetricOf("Available Budget",Peso(Sum(totals,"Available")),"","Budgets"));
                panel("Department budget breakdown",totals,FinancialColumns,"Budgets","Department budgets");
                var monthly=Enumerable.Range(0,6).Reverse().Select(i=>Editor.Month(DateTime.Today).AddMonths(-i))
                    .Select(month=>(month.ToString("MMM yyyy"),Peso(Sum(expenses.Where(r=>Editor.Month((DateTime)r["CreatedAt"])==month),"Amount")))).ToArray();
                panel("Monthly expenses",MetricTable(monthly),"Area,Value","Reports","Monthly expense report");
                panel("Recent purchase orders",purchases.Where(Ordered).ToArray(),OrderColumns,"Costs","Purchase orders");
                panel("Recent expenses",expenses,ExpenseColumns,"Expenses","Expenses");
                panel("Budget utilization",totals,"Department,Allocation,Committed,Utilization","Budgets","Department budgets");
                panel("Needs Attention",waiting,PurchaseColumns,"Approvals","Waiting for approval");
            }
            else
            {
                var deliveries=board("Deliveries");
                var incoming=deliveries.Where(Incoming).ToArray();
                SetMetrics(MetricOf("Incoming Deliveries",incoming.Length,"","Delivery","Incoming Deliveries"),
                    MetricOf("Awaiting Inspection",deliveries.Count(r=>OnStage(r,"Received")),"","Delivery","Awaiting Inspection"),
                    MetricOf("Delivery Issues",board("Discrepancies").Count(r=>!OnStage(r,"Resolved")),"","Delivery","Delivery Issues"),
                    MetricOf("Delivery History",deliveries.Count(r=>OnStage(r,"Stocked")),"","Delivery","Delivery History"));
                panel("Needs Your Attention",incoming.Where(r=>(bool)r["Overdue"] || (bool)r["Delayed"]).ToArray(),
                    "Id,Sku,Expected,Stage,Delayed","Delivery","Incoming Deliveries");
                panel("Upcoming Deliveries",incoming.OrderBy(r=>r["Expected"]).ToArray(),
                    "Id,Supplier,Sku,Expected,Stage","Delivery","Incoming Deliveries");
                var requests=board("Requests").Where(r=>Style.TextOf(r,"Department")=="Logistics").ToArray();
                panel("Requisition",requests,RequestColumns,null,null);
                var requisition=Style.Button("Open requisitions",true);
                requisition.Dock=DockStyle.Right;
                requisition.Click+=(sender,e)=>OpenLogisticsRequests();
                panels.Controls[panels.Controls.Count-1].Controls.Add(requisition);
                requisition.BringToFront();
            }
            status.Text="";
        }

        private static DataRow[] MetricTable(params (string Area,string Value)[] entries)
        {
            var table=new DataTable();
            table.Columns.Add("Area");
            table.Columns.Add("Value");
            foreach(var entry in entries) table.Rows.Add(entry.Area,entry.Value);
            return Rows(table);
        }

        private void AddDashboardPanel(TableLayoutPanel layout,string heading,DataRow[] rows,string columns,string destination,string tab)
        {
            int index=layout.Controls.Count;
            if (index%2==0) layout.RowStyles.Add(new RowStyle(SizeType.Absolute,226));
            var card=new Panel{Dock=DockStyle.Fill, BackColor=Style.Surface, Margin=new Padding(0,0,12,12),Padding=new Padding(12,8,12,10)};
            var bar=new Panel{Dock=DockStyle.Top,Height=41};
            bar.Controls.Add(new Label{Text=heading,Font=Style.Heading,Dock=DockStyle.Fill,AutoEllipsis=true,Padding=new Padding(0,6,5,0)});
            if(destination!=null)
            {
                var link=Style.Button("View all");
                link.Dock=DockStyle.Right;
                link.Click+=(s,e)=>OpenWorkspacePage(destination,tab);
                bar.Controls.Add(link);
            }
            if(rows.Length==0)
                card.Controls.Add(new Label{Text="No records yet.",Dock=DockStyle.Fill,ForeColor=Style.Muted,Padding=new Padding(2,12,0,0)});
            else
            {
                var table=new DataTable();
                var names=columns.Split(',').Where(rows[0].Table.Columns.Contains).ToArray();
                foreach(var name in names) table.Columns.Add(name,rows[0].Table.Columns[name].DataType);
                foreach(var row in rows.Take(5)) table.Rows.Add(names.Select(name=>row[name]).ToArray());
                var list=Style.Grid();
                list.RowTemplate.Height=25;
                list.DataSource=table;
                GridLabels(list);
                list.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
                foreach(DataGridViewColumn column in list.Columns) column.MinimumWidth=68;
                list.DefaultCellStyle.Font=Style.Body;
                card.Controls.Add(list);
            }
            card.Controls.Add(bar);
            layout.Controls.Add(card,index%2,index/2);
        }

        private void OpenLogisticsRequests()
        {
            var link=new PageLink("LogisticsRequests","Requisition","☰",new[]
            {
                Reqs("All requests",r=>Style.TextOf(r,"Department")=="Logistics"),
                Reqs("In Progress",r=>Style.TextOf(r,"Department")=="Logistics"&&WorkingRequest(r)),
                Reqs("Completed",r=>Style.TextOf(r,"Department")=="Logistics"&&OnStage(r,"Completed"))
            });
            navigation.SelectedIndex=-1;
            ShowPage(link);
        }
    }
}
