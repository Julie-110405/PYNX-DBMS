# PYNX offline WinForms UI mockup

This edition opens the PYNX login screen and all department workspaces using sample records held in memory. It needs no database, SQL scripts, server name, account setup, or internet connection.

## Run the preview

1. Right-click the downloaded ZIP in File Explorer and choose **Extract All**.
2. Open the extracted folder.
3. To see the UI immediately, open **Run_Demo** and double-click **Pynx.exe**. To open or edit the C# source, open **PYNX.sln** in Visual Studio, then press **F5**. If Visual Studio asks you to choose the startup project, right-click **Pynx** in Solution Explorer and choose **Set as Startup Project**.
4. Enter a demo email and password. Each account opens the matching department. Click **Log out** in the left sidebar to try another account.

The project targets **.NET Framework 4.8**. To build in Visual Studio, install the **.NET desktop development** workload and the **.NET Framework 4.8 targeting pack** if your installation asks for them.

## Demo logins

| Department | Email | Password |
|---|---|---|
| Admin | admin@gmail.com | admin123 |
| Marketing | marketing@gmail.com | marketing123 |
| Inventory | inventory@gmail.com | inventory123 |
| Procurement | procurement@gmail.com | procurement123 |
| Finance | finance@gmail.com | finance123 |
| Logistics | logistics@gmail.com | logistics123 |
| Supplier | supplier@gmail.com | supplier123 |

The **Demo accounts** button on the login screen shows this same list. These addresses act as offline usernames. The app does not connect to Gmail.

## Department menus

| Department | Sidebar and screen groups |
|---|---|
| Admin | Dashboard, Requisition, Project Designs, Inventory, Purchasing, Delivery, User Management, Finance, Receipts & Documents, Reports |
| Marketing | Dashboard, Requisition, Project Designs, Products & Materials, Request History, Notifications |
| Inventory | Dashboard, Requisition, Products, Purchasing & Deliveries, Inventory Reports |
| Procurement | Dashboard, Purchase Requests, Purchase Orders, Stock Reference, Suppliers, Delivery Tracking |
| Finance | Dashboard, Budget Approvals, Budget Monitoring, Expense Management, Purchasing Costs, Financial Reports |
| Logistics | Dashboard, Delivery. The Logistics dashboard also opens Requisition. |
| Supplier | Delivery. This is the additional preview workspace for the supplier step. |

All departments have **Log out**. The original PYNX logo, black sidebar and light workspace are retained. Navigation includes the department tabs, lists, forms and reporting views. For example, use **Marketing → Requisition** for the request form and **Finance → Expense Management → Refunds & Adjustments** for supplier adjustments.

The included requests, quantities, expenses, suppliers and dates are fictional. You can try actions such as submitting a request, approving it, releasing stock or inspecting a delivery. Changes remain visible as you log out and switch roles during the same run. Closing the app resets the demo to its original sample records. The source is a UI mockup with simplified in-memory business actions for review.
