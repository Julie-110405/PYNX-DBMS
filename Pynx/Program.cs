using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace Pynx
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            MockStore demo;
            try { demo = new MockStore(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "PYNX database error"); Environment.ExitCode = 1; return; }
            if (args.Contains("--initialize-db")) return;
            while (true)
            {
                using (var login = new LoginForm())
                {
                    if (login.ShowDialog() != DialogResult.OK) return;
                    demo.SetDepartment(login.Department);
                    using (var workspace = new MainForm(demo, login.Department, login.Email))
                    {
                        workspace.ShowDialog();
                        if (!workspace.SignedOut) return;
                    }
                }
            }
        }
    }

    internal static class DemoAccounts
    {
        public static readonly string[] Departments =
        {
            "Admin", "Marketing", "Inventory", "Procurement", "Finance", "Logistics", "Supplier"
        };

        public static string EmailFor(string department) => department.ToLowerInvariant() + "@gmail.com";
        public static string PasswordFor(string department) => department.ToLowerInvariant() + "123";

        public static string Authenticate(string email, string password)
        {
            return Departments.FirstOrDefault(department =>
                string.Equals(EmailFor(department), email.Trim(), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(PasswordFor(department), password, StringComparison.Ordinal));
        }
    }

    internal static class Brand
    {
        public static PictureBox Logo()
        {
            var picture = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "PYNX" };
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pynx.BrandLogo.png"))
            using (Image original = Image.FromStream(stream))
                picture.Image = new Bitmap(original);
            picture.Disposed += (sender, e) => picture.Image?.Dispose();
            return picture;
        }
    }

    internal sealed class LoginForm : Form
    {
        private readonly TextBox email = new TextBox { Width = 355, MaxLength = 128 };
        private readonly TextBox password = new TextBox { Width = 355, MaxLength = 128, UseSystemPasswordChar = true };
        private readonly Label feedback = new Label { Width = 355, Height = 68, ForeColor = Color.FromArgb(154, 44, 33) };
        public string Department { get; private set; }
        public string Email { get; private set; }

        public LoginForm()
        {
            Text = "PYNX • UI Demo Login";
            ClientSize = new Size(970, 598);
            MinimumSize = new Size(880, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Style.Canvas;
            Font = Style.Body;

            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49));
            Controls.Add(split);
            var brand = new Panel { Dock = DockStyle.Fill, BackColor = Style.Ink, Padding = new Padding(48, 34, 48, 42) };
            var left = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                BackColor = Style.Ink
            };
            brand.Controls.Add(left);
            split.Controls.Add(brand, 0, 0);
            var logo = Brand.Logo();
            logo.Size = new Size(320, 205);
            logo.Margin = new Padding(0, 12, 0, 20);
            left.Controls.Add(logo);
            left.Controls.Add(new Label
            {
                Text = "Managing business.\nConnecting operations.",
                Font = new Font("Georgia", 22), ForeColor = Style.Canvas, Width = 365, Height = 94,
                Margin = new Padding(3, 12, 3, 6)
            });
            left.Controls.Add(new Label { Text = "PYNX ERP SYSTEM", ForeColor = Color.Silver, AutoSize = true });
            var right = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                Padding = new Padding(34, 62, 12, 8), AutoScroll = true
            };
            split.Controls.Add(right, 1, 0);
            right.Controls.Add(new Label { Text = "Welcome back.", Font = new Font("Georgia", 29), AutoSize = true });
            right.Controls.Add(new Label
            {
                Text = "Log in to access your department workspace.", AutoSize = true,
                Margin = new Padding(3, 6, 3, 26), ForeColor = Style.Muted
            });
            Field(right, "Email", email);
            Field(right, "Password", password);
            var reveal = new CheckBox { Text = "Show password", AutoSize = true };
            reveal.CheckedChanged += (sender, e) => password.UseSystemPasswordChar = !reveal.Checked;
            right.Controls.Add(reveal);
            var login = Style.Button("Log in", true);
            login.Width = 355;
            login.AutoSize = false;
            login.Height = 43;
            login.Margin = new Padding(3, 13, 3, 8);
            login.Click += (sender, e) => SignIn();
            right.Controls.Add(login);
            AcceptButton = login;
            right.Controls.Add(feedback);
            var accounts = Style.Button("Demo accounts");
            accounts.Click += (sender, e) => ShowAccounts();
            right.Controls.Add(accounts);
            right.Controls.Add(new Label
            {
                Text = "Offline demo · Sample data only",
                Width = 355, Height = 24, ForeColor = Style.Muted
            });
            Shown += (sender, e) => email.Focus();
        }

        private static void Field(FlowLayoutPanel panel, string label, TextBox box)
        {
            panel.Controls.Add(new Label { Text = label, AutoSize = true });
            box.AccessibleName = label;
            box.Margin = new Padding(3, 3, 3, 11);
            panel.Controls.Add(box);
        }

        private void ShowAccounts()
        {
            string list = string.Join(Environment.NewLine, DemoAccounts.Departments.Select(dept =>
                DemoAccounts.EmailFor(dept) + "   /   " + DemoAccounts.PasswordFor(dept)));
            MessageBox.Show(this, list, "PYNX demo accounts", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void SignIn()
        {
            feedback.Text = "";
            if (string.IsNullOrWhiteSpace(email.Text) || password.Text.Length == 0)
            {
                feedback.Text = "Enter your department email and password.";
                return;
            }

            string selected = DemoAccounts.Authenticate(email.Text, password.Text);
            if (selected == null)
            {
                feedback.Text = "Email or password is incorrect. Click Demo accounts for the available logins.";
                password.SelectAll();
                password.Focus();
                return;
            }

            Department = selected;
            Email = DemoAccounts.EmailFor(selected);
            password.Clear();
            DialogResult = DialogResult.OK;
        }
    }
}
