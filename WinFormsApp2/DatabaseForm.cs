using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2
{
    // =====================================================
    //  The DATABASE module of the project (ADO.NET).
    //  A separate window opened from the home page. It uses the same look
    //  (SkyPanel / GlassPanel / PillButton / BarChart / DonutChart) and the same flights as the app.
    //    Tab 1  Bookings     : DataGridView + BindingSource + DataTable, search, filters, UPDATE, DELETE
    //    Tab 2  New booking  : INSERT inside a TRANSACTION (passenger + booking + payment)
    //    Tab 3  Reports      : statistics + charts calculated from the database
    // =====================================================
    class DatabaseForm : Form
    {
        private static readonly Color FieldColor = Color.FromArgb(62, 66, 88);
        private static readonly Color Accent = Color.FromArgb(41, 171, 255);
        private static readonly Color GoodGreen = Color.FromArgb(46, 160, 90);
        private static readonly Color Danger = Color.FromArgb(214, 66, 66);
        private static readonly Color SoftWhite = Color.FromArgb(70, 255, 255, 255);
        private static readonly Color CardFill = Color.FromArgb(165, 24, 28, 44);

        private GlassPanel header;
        private Label lblTitle;
        private PillButton btnClose;
        private PillButton[] tabButtons;
        private Panel[] pages;

        // ---- tab 1: bookings
        private DataGridView dgvBookings;
        private readonly BindingSource bsBookings = new BindingSource();
        private readonly DataTable dtBookings = new DataTable("Bookings");   // disconnected data
        private bool bookingsLoaded;
        private TextBox txtSearch, txtFirst, txtLast, txtPassport, txtPhone, txtEmail;
        private ComboBox cmbCity, cmbMethod;
        private DateTimePicker dtpDate;
        private Label lblSelected, lblStatus;
        private readonly System.Windows.Forms.Timer searchTimer = new System.Windows.Forms.Timer { Interval = 300 };

        // ---- tab 2: new booking
        private GlassPanel newCard;
        private ComboBox cmbFlight, cmbSeat, cmbPay;
        private DateTimePicker dtpNewDate;
        private TextBox txtNFirst, txtNLast, txtNPassport, txtNPhone, txtNEmail, txtNDetail;
        private Label lblPrice, lblNewStatus;

        // ---- tab 3: reports
        private Label[] statValues;
        private BarChart barChart;
        private DonutChart donut;

        public DatabaseForm()
        {
            Text = "AeroBook - Database";
            ClientSize = new Size(1200, 740);
            MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 10F);
            BackColor = Color.FromArgb(30, 34, 48);
            DoubleBuffered = true;

            BuildUI();
            Load += DatabaseForm_Load;
            FormClosed += (s, e) => searchTimer.Dispose();
        }

        private void DatabaseForm_Load(object sender, EventArgs e)
        {
            // creates the database, tables and sample data on the first run
            string error = AeroDb.TryEnsureCreated();
            if (error != null)
            {
                MessageBox.Show("Could not open the database.\n\n" + error +
                                "\n\nMake sure SQL Server LocalDB is installed (Visual Studio Installer -> Individual components).",
                    "AeroBook", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }
            LoadFlightsCombo();
            ShowTab(0);
        }

        // One place that turns SqlException numbers into clear messages
        private void ShowDbError(SqlException ex, string action)
        {
            string hint;
            switch (ex.Number)
            {
                case 2627:
                case 2601:
                    hint = "This value already exists (duplicate key).";
                    break;
                case 547:
                    hint = "The data is linked to other records (constraint violation).";
                    break;
                case 208:
                    hint = "A required table is missing in the database.";
                    break;
                case -1:
                case 2:
                case 53:
                case 4060:
                case 18456:
                    hint = "Cannot connect to the database. Make sure SQL Server LocalDB is running.";
                    break;
                default:
                    hint = ex.Message;
                    break;
            }
            MessageBox.Show(action + " failed.\n\n" + hint, "AeroBook", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // =====================================================
        //  Small UI helpers
        // =====================================================
        private Label MakeLabel(string text, float size, FontStyle style, Color color, ContentAlignment align)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", size, style),
                ForeColor = color,
                BackColor = Color.Transparent,
                TextAlign = align,
                UseMnemonic = false
            };
        }

        private Label Caption(string text, bool right)
        {
            var l = MakeLabel(text, 10F, FontStyle.Regular, Color.White, ContentAlignment.BottomLeft);
            l.Dock = DockStyle.Fill;
            l.Margin = new Padding(right ? 8 : 0, 0, right ? 0 : 8, 0);
            l.Padding = new Padding(4, 0, 0, 3);
            return l;
        }

        private Label PanelTitle(string text)
        {
            return MakeLabel(text, 13F, FontStyle.Bold, Color.White, ContentAlignment.MiddleLeft);
        }

        private TextBox MakeBox(int maxLength)
        {
            var t = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = FieldColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11F),
                MaxLength = maxLength
            };
            return t;
        }

        private ComboBox MakeCombo(object[] items)
        {
            var c = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = FieldColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.5F)
            };
            c.Items.AddRange(items);
            if (c.Items.Count > 0) c.SelectedIndex = 0;
            return c;
        }

        private GlassPanel FieldBox(Control input, bool right)
        {
            var box = new GlassPanel
            {
                Radius = 14,
                Fill = FieldColor,
                Border = Color.FromArgb(70, 255, 255, 255),
                Dock = DockStyle.Fill,
                Margin = new Padding(right ? 8 : 0, 0, right ? 0 : 8, 4),
                Padding = new Padding(14, 10, 14, 0)
            };
            input.Dock = DockStyle.Top;
            box.Controls.Add(input);
            return box;
        }

        private GlassPanel Glass(Padding padding, Padding margin)
        {
            return new GlassPanel
            {
                Dock = DockStyle.Fill,
                Radius = 28,
                Fill = CardFill,
                Padding = padding,
                Margin = margin
            };
        }

        private PillButton Pill(string text, Color fill, Color textColor, string glyph, Padding margin)
        {
            var b = new PillButton
            {
                Text = text,
                Fill = fill,
                TextColor = textColor,
                Dock = DockStyle.Fill,
                Margin = margin
            };
            if (glyph == null) b.ShowIcon = false;
            else { b.Glyph = glyph; b.IconBack = Color.White; b.IconFore = fill; }
            return b;
        }

        private static void AddSpan(TableLayoutPanel t, Control c, int col, int row)
        {
            t.Controls.Add(c, col, row);
            t.SetColumnSpan(c, 2);
        }

        private static TableLayoutPanel MakeTable(int cols, int[] rowHeights)
        {
            var t = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ColumnCount = cols,
                RowCount = rowHeights.Length
            };
            for (int i = 0; i < cols; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));
            foreach (int h in rowHeights) t.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
            return t;
        }

        // Only digits (+ the extra characters you allow) can be typed
        private static void Restrict(TextBox t, string extra)
        {
            t.KeyPress += (s, e) =>
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar) && extra.IndexOf(e.KeyChar) < 0)
                    e.Handled = true;
            };
        }

        // Only letters, spaces, apostrophes and hyphens (works with Arabic letters too)
        private static void LettersOnly(TextBox t)
        {
            t.KeyPress += (s, e) =>
            {
                if (!char.IsControl(e.KeyChar) && !char.IsLetter(e.KeyChar) && " '-".IndexOf(e.KeyChar) < 0)
                    e.Handled = true;
            };
        }

        private static void PassportKeys(TextBox t)
        {
            t.CharacterCasing = CharacterCasing.Upper;
            t.KeyPress += (s, e) =>
            {
                if (!char.IsControl(e.KeyChar) && !char.IsLetterOrDigit(e.KeyChar)) e.Handled = true;
            };
        }

        private static string Proper(string s)
        {
            return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToLower(CultureInfo.CurrentCulture));
        }

        private const string NamePattern = @"^\p{L}[\p{L}\s'\-]+$";

        // =====================================================
        //  Window: header + 3 tabs
        // =====================================================
        private void BuildUI()
        {
            var root = new SkyPanel { Dock = DockStyle.Fill, OverlayStrength = 1.5f, Padding = new Padding(28, 18, 28, 22) };
            Controls.Add(root);

            var host = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(0, 14, 0, 0) };

            header = new GlassPanel
            {
                Dock = DockStyle.Top,
                Height = 64,
                Radius = 32,
                Fill = Color.FromArgb(60, 255, 255, 255),
                Border = Color.FromArgb(50, 255, 255, 255)
            };
            lblTitle = MakeLabel("\u2708  AeroBook  \u00B7  Database", 15F, FontStyle.Bold, Color.White, ContentAlignment.MiddleLeft);
            lblTitle.Font = new Font("Segoe UI Symbol", 15F, FontStyle.Bold);
            lblTitle.AutoSize = true;
            header.Controls.Add(lblTitle);

            string[] names = { "Bookings", "New booking", "Reports" };
            tabButtons = new PillButton[3];
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var b = new PillButton { Text = names[i], ShowIcon = false, Size = new Size(140, 40) };
                b.Click += (s, e) => ShowTab(idx);
                tabButtons[i] = b;
                header.Controls.Add(b);
            }
            btnClose = new PillButton { Text = "Close", ShowIcon = false, Fill = Color.White, TextColor = Color.FromArgb(24, 18, 80), Size = new Size(100, 40) };
            btnClose.Click += (s, e) => Close();
            header.Controls.Add(btnClose);
            header.Resize += (s, e) => LayoutHeader();

            pages = new Panel[]
            {
                BuildBookingsPage(),
                BuildNewBookingPage(),
                BuildReportsPage()
            };
            foreach (var p in pages) host.Controls.Add(p);

            root.Controls.Add(host);      // Fill first
            root.Controls.Add(header);    // then Top
            LayoutHeader();
        }

        private void LayoutHeader()
        {
            if (header == null) return;
            lblTitle.Location = new Point(26, (header.Height - lblTitle.PreferredHeight) / 2);
            btnClose.Location = new Point(header.Width - btnClose.Width - 14, (header.Height - btnClose.Height) / 2);
            int x = btnClose.Left - 20 - 3 * 148;
            for (int i = 0; i < 3; i++)
            {
                tabButtons[i].Location = new Point(x + i * 148, (header.Height - 40) / 2);
            }
        }

        private void ShowTab(int index)
        {
            for (int i = 0; i < 3; i++)
            {
                bool on = i == index;
                pages[i].Visible = on;
                tabButtons[i].Fill = on ? Accent : SoftWhite;
                tabButtons[i].TextColor = on ? Color.FromArgb(10, 20, 40) : Color.White;
                tabButtons[i].Invalidate();
            }
            if (index == 0) RefreshBookings();
            else if (index == 1) LoadSeats();
            else RefreshReports();
        }

        // =====================================================
        //  TAB 1: Bookings (read, search, filter, update, delete)
        // =====================================================
        private Panel BuildBookingsPage()
        {
            var page = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

            var main = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ColumnCount = 2,
                RowCount = 1
            };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            main.Controls.Add(BuildGridPanel(), 0, 0);
            main.Controls.Add(BuildEditPanel(), 1, 0);
            page.Controls.Add(main);

            // the search box waits 300 ms after the last key, then queries the database
            searchTimer.Tick += (s, e) => { searchTimer.Stop(); RefreshBookings(); };

            bsBookings.CurrentChanged += (s, e) =>
            {
                var r = bsBookings.Current as DataRowView;
                lblSelected.Text = r == null
                    ? "Select a booking from the table"
                    : string.Format("{0}  \u00B7  {1}  \u00B7  Seat {2}", r["Reference"], r["FlightNo"], r["Seat"]);
            };
            return page;
        }

        private Control BuildGridPanel()
        {
            var panel = Glass(new Padding(20, 14, 20, 16), new Padding(0, 0, 10, 0));

            // --- toolbar: search + filters
            var bar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Color.Transparent };

            txtSearch = MakeBox(40);
            txtSearch.PlaceholderText = "Search name, passport or reference";
            txtSearch.TextChanged += (s, e) => { searchTimer.Stop(); searchTimer.Start(); };
            var searchBox = FieldBox(txtSearch, false);
            searchBox.Dock = DockStyle.None;
            searchBox.Margin = Padding.Empty;
            searchBox.SetBounds(0, 2, 250, 40);

            var cities = new[] { "Cairo", "Alexandria", "Dubai", "London", "Riyadh", "Paris", "Istanbul" };
            cmbCity = MakeCombo(new object[] { "All cities" }.Concat(cities).ToArray());
            cmbMethod = MakeCombo(new object[] { "All payments", "Credit / Debit card", "Mobile wallet", "Cash at airport" });
            cmbCity.SetBounds(262, 9, 130, 28);
            cmbMethod.SetBounds(402, 9, 170, 28);
            cmbCity.SelectedIndexChanged += (s, e) => RefreshBookings();
            cmbMethod.SelectedIndexChanged += (s, e) => RefreshBookings();
            bar.Controls.AddRange(new Control[] { searchBox, cmbCity, cmbMethod });

            // --- DataGridView
            dgvBookings = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                BackgroundColor = Color.FromArgb(28, 32, 48),
                GridColor = Color.FromArgb(52, 58, 80),
                EnableHeadersVisualStyles = false,
                Font = new Font("Segoe UI", 10F)
            };
            dgvBookings.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(20, 24, 38);
            dgvBookings.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(150, 215, 255);
            dgvBookings.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 10F);
            dgvBookings.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(20, 24, 38);
            dgvBookings.ColumnHeadersHeight = 36;
            dgvBookings.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgvBookings.RowTemplate.Height = 32;
            dgvBookings.DefaultCellStyle.BackColor = Color.FromArgb(28, 32, 48);
            dgvBookings.DefaultCellStyle.ForeColor = Color.White;
            dgvBookings.DefaultCellStyle.SelectionBackColor = Color.FromArgb(33, 150, 243);
            dgvBookings.DefaultCellStyle.SelectionForeColor = Color.White;
            typeof(DataGridView).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(dgvBookings, true, null);

            // hide the technical columns and give nice headers (runs after every data binding)
            dgvBookings.DataBindingComplete += (s, e) =>
            {
                foreach (string name in new[] { "BookingId", "Phone", "Email", "IsPaid" })
                    if (dgvBookings.Columns.Contains(name)) dgvBookings.Columns[name].Visible = false;

                Action<string, string> head = (col, text) =>
                {
                    if (dgvBookings.Columns.Contains(col)) dgvBookings.Columns[col].HeaderText = text;
                };
                head("FlightNo", "Flight");
                head("FirstName", "First name");
                head("LastName", "Last name");
                head("PayMethod", "Payment");
                head("DepartureDate", "Date");
                if (dgvBookings.Columns.Contains("DepartureDate"))
                    dgvBookings.Columns["DepartureDate"].DefaultCellStyle.Format = "dd/MM/yyyy";
                if (dgvBookings.Columns.Contains("Price"))
                    dgvBookings.Columns["Price"].DefaultCellStyle.Format = "$0";
            };

            var title = PanelTitle("All bookings (from the database)");
            title.Dock = DockStyle.Top;
            title.Height = 34;

            panel.Controls.Add(dgvBookings);   // Fill first
            panel.Controls.Add(bar);           // then the Top controls
            panel.Controls.Add(title);
            return panel;
        }

        private Control BuildEditPanel()
        {
            var panel = Glass(new Padding(20, 14, 20, 14), new Padding(10, 0, 0, 0));

            // 0 title | 1 selected | 2-3 first/last | 4-5 passport/phone | 6-7 email/date | 8 update/delete | 9 reload/rollback | 10 status
            var t = MakeTable(2, new[] { 36, 30, 24, 46, 24, 46, 24, 46, 54, 54, 70 });

            txtFirst = MakeBox(30);
            txtLast = MakeBox(30);
            txtPassport = MakeBox(9);
            txtPhone = MakeBox(18);
            txtEmail = MakeBox(60);
            LettersOnly(txtFirst);
            LettersOnly(txtLast);
            PassportKeys(txtPassport);
            Restrict(txtPhone, "+- ");
            foreach (var tb in new[] { txtFirst, txtLast, txtPassport, txtPhone, txtEmail })
                tb.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UpdateSelectedBooking(); }
                };

            dtpDate = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Font = new Font("Segoe UI", 11F)
            };

            lblSelected = MakeLabel("Select a booking from the table", 10F, FontStyle.Regular, Accent, ContentAlignment.MiddleLeft);
            lblSelected.Dock = DockStyle.Fill;
            lblStatus = MakeLabel("", 9.5F, FontStyle.Regular, Color.FromArgb(190, 205, 230), ContentAlignment.TopLeft);
            lblStatus.Dock = DockStyle.Fill;

            var btnUpdate = Pill("Update", GoodGreen, Color.White, "\u2713", new Padding(0, 4, 6, 4));
            var btnDelete = Pill("Delete", Danger, Color.White, "\u2715", new Padding(6, 4, 0, 4));
            var btnReload = Pill("Reload", SoftWhite, Color.White, null, new Padding(0, 4, 6, 4));
            var btnRollback = Pill("Test rollback", SoftWhite, Color.White, null, new Padding(6, 4, 0, 4));
            btnUpdate.Click += (s, e) => UpdateSelectedBooking();
            btnDelete.Click += (s, e) => DeleteSelectedBooking();
            btnReload.Click += (s, e) => RefreshBookings();
            btnRollback.Click += (s, e) => RunRollbackDemo();

            var tip = new ToolTip { InitialDelay = 300 };
            tip.SetToolTip(btnUpdate, "Save the changes of the selected booking to the database");
            tip.SetToolTip(btnDelete, "Delete the selected booking from the database");
            tip.SetToolTip(btnRollback, "Transaction demo: step 2 fails, so step 1 is rolled back");

            AddSpan(t, PanelTitle("Edit the selected booking"), 0, 0);
            AddSpan(t, lblSelected, 0, 1);
            t.Controls.Add(Caption("First name", false), 0, 2);
            t.Controls.Add(Caption("Last name", true), 1, 2);
            t.Controls.Add(FieldBox(txtFirst, false), 0, 3);
            t.Controls.Add(FieldBox(txtLast, true), 1, 3);
            t.Controls.Add(Caption("Passport", false), 0, 4);
            t.Controls.Add(Caption("Phone", true), 1, 4);
            t.Controls.Add(FieldBox(txtPassport, false), 0, 5);
            t.Controls.Add(FieldBox(txtPhone, true), 1, 5);
            t.Controls.Add(Caption("Email (optional)", false), 0, 6);
            t.Controls.Add(Caption("Departure date", true), 1, 6);
            t.Controls.Add(FieldBox(txtEmail, false), 0, 7);
            t.Controls.Add(FieldBox(dtpDate, true), 1, 7);
            t.Controls.Add(btnUpdate, 0, 8);
            t.Controls.Add(btnDelete, 1, 8);
            t.Controls.Add(btnReload, 0, 9);
            t.Controls.Add(btnRollback, 1, 9);
            AddSpan(t, lblStatus, 0, 10);

            panel.Controls.Add(t);
            return panel;
        }

        // Data binding: the edit fields follow the selected row of the BindingSource
        // (one-way: typing never changes the table, only the Update button writes to the database)
        private void BindEditFields()
        {
            Bind(txtFirst, "Text", "FirstName", "");
            Bind(txtLast, "Text", "LastName", "");
            Bind(txtPassport, "Text", "Passport", "");
            Bind(txtPhone, "Text", "Phone", "");
            Bind(txtEmail, "Text", "Email", "");          // Email can be NULL -> shown as empty text
            Bind(dtpDate, "Value", "DepartureDate", null);
        }

        private void Bind(Control c, string property, string column, object nullValue)
        {
            c.DataBindings.Add(property, bsBookings, column, true, DataSourceUpdateMode.Never, nullValue);
        }

        // SELECT with the search text and the filters -> DataTable (SqlDataAdapter.Fill) -> BindingSource -> DataGridView
        private void RefreshBookings(int keepId = -1)
        {
            if (cmbCity == null || cmbMethod == null || txtSearch == null || lblStatus == null) return;

            string city = cmbCity.SelectedIndex > 0 ? cmbCity.SelectedItem.ToString() : null;
            string method = cmbMethod.SelectedIndex > 0 ? cmbMethod.SelectedItem.ToString() : null;

            try
            {
                AeroDb.FillBookings(dtBookings, city, method, txtSearch.Text.Trim());

                if (!bookingsLoaded)
                {
                    // the table has its columns now, so the bindings can be created
                    bsBookings.DataSource = dtBookings;
                    dgvBookings.DataSource = bsBookings;
                    BindEditFields();
                    bookingsLoaded = true;
                }

                if (keepId > 0)
                {
                    int pos = bsBookings.Find("BookingId", keepId);
                    if (pos >= 0) bsBookings.Position = pos;
                }

                lblStatus.Text = string.Format("{0} booking(s) shown.", dtBookings.Rows.Count);
            }
            catch (SqlException ex)
            {
                ShowDbError(ex, "Loading the bookings");
            }
        }

        // Select a record -> values are already in the controls -> edit -> UPDATE -> refresh
        private void UpdateSelectedBooking()
        {
            var row = bsBookings.Current as DataRowView;
            if (row == null)
            {
                MessageBox.Show("Please select a booking from the table first.", "AeroBook",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string first = txtFirst.Text.Trim(), last = txtLast.Text.Trim();
            string passport = txtPassport.Text.Trim(), phone = txtPhone.Text.Trim(), email = txtEmail.Text.Trim();

            // --- validation (before touching the database)
            if (!Regex.IsMatch(first, NamePattern)) { Warn(lblStatus, "Please enter a valid first name.", txtFirst); return; }
            if (!Regex.IsMatch(last, NamePattern)) { Warn(lblStatus, "Please enter a valid last name.", txtLast); return; }
            if (!Regex.IsMatch(passport, "^[A-Za-z0-9]{6,9}$")) { Warn(lblStatus, "Passport must be 6-9 letters or digits.", txtPassport); return; }
            int digits = phone.Count(c => char.IsDigit(c));
            if (digits < 7 || digits > 15) { Warn(lblStatus, "Phone must have 7-15 digits.", txtPhone); return; }
            if (email != "" && !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) { Warn(lblStatus, "The email address is not valid (or leave it empty).", txtEmail); return; }

            int id = Convert.ToInt32(row["BookingId"]);
            try
            {
                int affected = AeroDb.UpdateBooking(id, Proper(first), Proper(last), passport.ToUpperInvariant(),
                                                    phone, email, dtpDate.Value);
                RefreshBookings(id);
                lblStatus.Text = "Updated successfully (" + affected + " rows affected).";
            }
            catch (SqlException ex)
            {
                ShowDbError(ex, "Update");
            }
        }

        private static void Warn(Label target, string message, Control focus)
        {
            target.Text = message;
            focus.Focus();
        }

        // DELETE by primary key -> refresh
        private void DeleteSelectedBooking()
        {
            var row = bsBookings.Current as DataRowView;
            if (row == null)
            {
                MessageBox.Show("Please select a booking from the table first.", "AeroBook",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int id = Convert.ToInt32(row["BookingId"]);
            var answer = MessageBox.Show(
                string.Format("Delete booking {0} (seat {1} on {2})?", row["Reference"], row["Seat"], row["FlightNo"]),
                "AeroBook", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            try
            {
                int affected = AeroDb.DeleteBooking(id);
                RefreshBookings();
                lblStatus.Text = "Deleted (" + affected + " row affected).";
            }
            catch (SqlException ex)
            {
                ShowDbError(ex, "Delete");
            }
        }

        // Transaction demo: Commit works in "New booking", Rollback is shown here
        private void RunRollbackDemo()
        {
            try
            {
                string result = AeroDb.DemoRollback();
                MessageBox.Show(result, "AeroBook - Transaction demo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshBookings();
            }
            catch (SqlException ex)
            {
                ShowDbError(ex, "Transaction demo");
            }
        }

        // =====================================================
        //  TAB 2: New booking (INSERT inside a transaction)
        // =====================================================
        private Panel BuildNewBookingPage()
        {
            var page = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

            newCard = new GlassPanel
            {
                Radius = 30,
                Fill = Color.FromArgb(190, 14, 22, 46),
                Border = Color.FromArgb(70, 255, 255, 255),
                Padding = new Padding(36, 18, 36, 14)
            };
            int[] heights = { 36, 22, 44, 22, 44, 22, 44, 22, 44, 22, 44, 22, 44, 52, 28 };
            // 0 title | 1-2 flight | 3-4 date/seat | 5-6 first/last | 7-8 passport/phone | 9-10 email/method | 11-12 detail/price | 13 buttons | 14 status
            var t = MakeTable(2, heights);

            cmbFlight = MakeCombo(new object[0]);
            cmbSeat = MakeCombo(new object[0]);
            cmbPay = MakeCombo(new object[] { "Credit / Debit card", "Mobile wallet", "Cash at airport" });
            dtpNewDate = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                MinDate = DateTime.Today,
                Value = DateTime.Today.AddDays(7),
                Font = new Font("Segoe UI", 11F)
            };
            txtNFirst = MakeBox(30);
            txtNLast = MakeBox(30);
            txtNPassport = MakeBox(9);
            txtNPhone = MakeBox(18);
            txtNEmail = MakeBox(60);
            txtNDetail = MakeBox(18);
            LettersOnly(txtNFirst);
            LettersOnly(txtNLast);
            PassportKeys(txtNPassport);
            Restrict(txtNPhone, "+- ");
            Restrict(txtNDetail, "+- ");

            lblPrice = MakeLabel("Price: -", 14F, FontStyle.Bold, Accent, ContentAlignment.BottomLeft);
            lblPrice.Dock = DockStyle.Fill;
            lblPrice.Margin = new Padding(8, 0, 0, 4);
            lblNewStatus = MakeLabel("", 9.5F, FontStyle.Regular, Color.FromArgb(255, 138, 128), ContentAlignment.MiddleCenter);
            lblNewStatus.Dock = DockStyle.Fill;

            // events
            cmbFlight.SelectedIndexChanged += (s, e) => { UpdatePrice(); LoadSeats(); };
            cmbPay.SelectedIndexChanged += (s, e) => UpdateDetailField();

            var btnSave = Pill("Save booking", GoodGreen, Color.White, "\u2713", new Padding(0, 4, 6, 4));
            var btnClear = Pill("Clear", SoftWhite, Color.White, null, new Padding(6, 4, 0, 4));
            btnSave.Click += (s, e) => SaveNewBooking();
            btnClear.Click += (s, e) => ClearNewBooking();

            AddSpan(t, MakeLabel("New booking  (saved with a transaction)", 15F, FontStyle.Bold, Color.White, ContentAlignment.MiddleCenter), 0, 0);
            AddSpan(t, Caption("Flight", false), 0, 1);
            AddSpan(t, FieldBox(cmbFlight, false), 0, 2);
            t.Controls.Add(Caption("Departure date", false), 0, 3);
            t.Controls.Add(Caption("Seat (free seats only)", true), 1, 3);
            t.Controls.Add(FieldBox(dtpNewDate, false), 0, 4);
            t.Controls.Add(FieldBox(cmbSeat, true), 1, 4);
            t.Controls.Add(Caption("First name", false), 0, 5);
            t.Controls.Add(Caption("Last name", true), 1, 5);
            t.Controls.Add(FieldBox(txtNFirst, false), 0, 6);
            t.Controls.Add(FieldBox(txtNLast, true), 1, 6);
            t.Controls.Add(Caption("Passport", false), 0, 7);
            t.Controls.Add(Caption("Phone", true), 1, 7);
            t.Controls.Add(FieldBox(txtNPassport, false), 0, 8);
            t.Controls.Add(FieldBox(txtNPhone, true), 1, 8);
            t.Controls.Add(Caption("Email (optional)", false), 0, 9);
            t.Controls.Add(Caption("Payment method", true), 1, 9);
            t.Controls.Add(FieldBox(txtNEmail, false), 0, 10);
            t.Controls.Add(FieldBox(cmbPay, true), 1, 10);
            t.Controls.Add(Caption("Payment detail", false), 0, 11);
            t.Controls.Add(FieldBox(txtNDetail, false), 0, 12);
            t.Controls.Add(lblPrice, 1, 12);
            t.Controls.Add(btnSave, 0, 13);
            t.Controls.Add(btnClear, 1, 13);
            AddSpan(t, lblNewStatus, 0, 14);

            newCard.Controls.Add(t);
            page.Controls.Add(newCard);
            page.Resize += (s, e) => CenterNewCard(page);
            page.VisibleChanged += (s, e) => CenterNewCard(page);
            UpdateDetailField();
            return page;
        }

        private void CenterNewCard(Panel page)
        {
            int h = newCard.Padding.Vertical;
            foreach (RowStyle rs in ((TableLayoutPanel)newCard.Controls[0]).RowStyles) h += (int)rs.Height;
            newCard.Size = new Size(760, h);
            newCard.Location = new Point(Math.Max(0, (page.Width - newCard.Width) / 2), Math.Max(0, (page.Height - h) / 2));
        }

        // fills the flight combo box from the database (SELECT, SqlDataReader)
        private void LoadFlightsCombo()
        {
            try
            {
                List<DbFlight> flights = AeroDb.GetFlights();
                cmbFlight.Items.Clear();
                foreach (var f in flights) cmbFlight.Items.Add(f);
                if (cmbFlight.Items.Count > 0) cmbFlight.SelectedIndex = 0;
            }
            catch (SqlException ex)
            {
                ShowDbError(ex, "Loading the flights");
            }
        }

        private void UpdatePrice()
        {
            var f = cmbFlight.SelectedItem as DbFlight;
            lblPrice.Text = f == null ? "Price: -" : "Price: $" + f.Price;
        }

        // only the seats that are not booked yet are offered
        private void LoadSeats()
        {
            if (cmbFlight == null || cmbSeat == null) return;
            var f = cmbFlight.SelectedItem as DbFlight;
            cmbSeat.Items.Clear();
            if (f == null) return;
            try
            {
                foreach (SeatItem s in AeroDb.GetFreeSeats(f.No)) cmbSeat.Items.Add(s);
                if (cmbSeat.Items.Count > 0) cmbSeat.SelectedIndex = 0;
                lblNewStatus.ForeColor = Color.FromArgb(190, 205, 230);
                lblNewStatus.Text = cmbSeat.Items.Count + " free seat(s) on " + f.No + ".";
            }
            catch (SqlException ex)
            {
                ShowDbError(ex, "Loading the seats");
            }
        }

        // the "payment detail" field depends on the payment method
        private void UpdateDetailField()
        {
            if (cmbPay == null || txtNDetail == null) return;
            int i = cmbPay.SelectedIndex;
            txtNDetail.Enabled = i != 2;
            txtNDetail.MaxLength = i == 0 ? 4 : 18;
            txtNDetail.Text = "";
            txtNDetail.PlaceholderText = i == 0 ? "last 4 digits of the card" : i == 1 ? "wallet phone number" : "not needed";
        }

        private void NewError(string message, Control focus)
        {
            lblNewStatus.ForeColor = Color.FromArgb(255, 138, 128);
            lblNewStatus.Text = message;
            if (focus != null) focus.Focus();
        }

        // INSERT (transaction): passenger + booking + payment are saved together, or not at all
        private void SaveNewBooking()
        {
            var flight = cmbFlight.SelectedItem as DbFlight;
            var seat = cmbSeat.SelectedItem as SeatItem;
            string first = txtNFirst.Text.Trim(), last = txtNLast.Text.Trim();
            string passport = txtNPassport.Text.Trim(), phone = txtNPhone.Text.Trim(), email = txtNEmail.Text.Trim();
            string detail = txtNDetail.Text.Trim();
            int method = cmbPay.SelectedIndex;

            // --- validation (before touching the database)
            if (flight == null) { NewError("Please choose a flight.", cmbFlight); return; }
            if (seat == null) { NewError("There is no free seat on this flight.", cmbSeat); return; }
            if (!Regex.IsMatch(first, NamePattern)) { NewError("Please enter a valid first name.", txtNFirst); return; }
            if (!Regex.IsMatch(last, NamePattern)) { NewError("Please enter a valid last name.", txtNLast); return; }
            if (!Regex.IsMatch(passport, "^[A-Za-z0-9]{6,9}$")) { NewError("Passport must be 6-9 letters or digits.", txtNPassport); return; }
            int digits = phone.Count(c => char.IsDigit(c));
            if (digits < 7 || digits > 15) { NewError("Phone must have 7-15 digits.", txtNPhone); return; }
            if (email != "" && !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) { NewError("The email address is not valid (or leave it empty).", txtNEmail); return; }
            if (method == 0 && !Regex.IsMatch(detail, @"^\d{4}$")) { NewError("Enter the last 4 digits of the card.", txtNDetail); return; }
            if (method == 1 && (detail.Count(c => char.IsDigit(c)) < 10 || detail.Count(c => char.IsDigit(c)) > 15)) { NewError("Enter a valid wallet phone number (10-15 digits).", txtNDetail); return; }

            var b = new DbNewBooking
            {
                Reference = AeroDb.NewReference(),
                FlightNo = flight.No,
                SeatRow = seat.Row,
                SeatCol = seat.Col,
                Price = flight.Price,
                DepartureDate = dtpNewDate.Value.Date,
                FirstName = Proper(first),
                LastName = Proper(last),
                Passport = passport.ToUpperInvariant(),
                Phone = phone,
                Email = email,
                PayMethod = cmbPay.SelectedItem.ToString(),
                PayDetail = method == 0 ? "ending " + detail : method == 1 ? detail : "",
                Paid = method != 2
            };

            try
            {
                AeroDb.CreateBooking(b);
            }
            catch (SeatTakenException ex)
            {
                MessageBox.Show(ex.Message + "\nNothing was saved. Please choose another seat.", "AeroBook",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadSeats();
                return;
            }
            catch (SqlException ex)
            {
                ShowDbError(ex, "Saving the booking");
                return;
            }

            MessageBox.Show("Booking saved.\nReference: " + b.Reference + "   Seat: " + seat.Label,
                "AeroBook", MessageBoxButtons.OK, MessageBoxIcon.Information);
            ClearNewBooking();
            LoadSeats();
        }

        private void ClearNewBooking()
        {
            foreach (var t in new[] { txtNFirst, txtNLast, txtNPassport, txtNPhone, txtNEmail }) t.Text = "";
            UpdateDetailField();
            lblNewStatus.Text = "";
        }

        // =====================================================
        //  TAB 3: Reports / statistics / charts (calculated from the database)
        // =====================================================
        private Panel BuildReportsPage()
        {
            var page = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ColumnCount = 1,
                RowCount = 2
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // five statistic cards
            string[] caps = { "Bookings", "Revenue (paid)", "Average ticket", "Top flight", "Pay at airport" };
            var cards = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ColumnCount = 5,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 10)
            };
            for (int i = 0; i < 5; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            statValues = new Label[5];
            for (int i = 0; i < 5; i++)
            {
                var card = Glass(new Padding(16, 8, 16, 6), new Padding(i == 0 ? 0 : 6, 0, i == 4 ? 0 : 6, 0));
                card.Radius = 20;
                var val = MakeLabel("-", 17F, FontStyle.Bold, Accent, ContentAlignment.MiddleLeft);
                val.Dock = DockStyle.Top;
                val.Height = 36;
                var cap = MakeLabel(caps[i], 9.5F, FontStyle.Regular, Color.FromArgb(170, 185, 215), ContentAlignment.TopLeft);
                cap.Dock = DockStyle.Fill;
                card.Controls.Add(cap);
                card.Controls.Add(val);
                cards.Controls.Add(card, i, 0);
                statValues[i] = val;
            }
            content.Controls.Add(cards, 0, 0);

            // charts
            var charts = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty
            };
            charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            charts.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            barChart = new BarChart();
            donut = new DonutChart();
            charts.Controls.Add(ChartPanel("Busiest flights (seat occupancy %)", barChart, new Padding(0, 0, 10, 0)), 0, 0);
            charts.Controls.Add(ChartPanel("Overall seat occupancy", donut, new Padding(10, 0, 0, 0)), 1, 0);
            content.Controls.Add(charts, 0, 1);

            page.Controls.Add(content);
            return page;
        }

        private GlassPanel ChartPanel(string title, Control chart, Padding margin)
        {
            var panel = Glass(new Padding(20, 14, 20, 16), margin);
            var t = PanelTitle(title);
            t.Dock = DockStyle.Top;
            t.Height = 36;
            chart.Dock = DockStyle.Fill;
            panel.Controls.Add(chart);   // Fill first
            panel.Controls.Add(t);       // then Top
            return panel;
        }

        private void RefreshReports()
        {
            try
            {
                // ExecuteScalar: single values
                statValues[0].Text = AeroDb.CountBookings().ToString(CultureInfo.InvariantCulture);
                statValues[1].Text = "$" + AeroDb.PaidRevenue().ToString(CultureInfo.InvariantCulture);
                statValues[2].Text = "$" + AeroDb.AverageTicket().ToString("0.0", CultureInfo.InvariantCulture);
                string top = AeroDb.TopFlight();
                statValues[3].Text = top ?? "-";
                statValues[4].Text = AeroDb.UnpaidCount().ToString(CultureInfo.InvariantCulture);

                // ExecuteReader: chart data
                var names = new List<string>();
                var percents = new List<float>();
                AeroDb.GetBusiestFlights(8, names, percents);
                barChart.Highlight = top;
                barChart.SetData(names, percents);

                int booked = AeroDb.CountBookings();
                donut.SetData(booked, AeroDb.CountFlights() * AeroDb.Capacity);
            }
            catch (SqlException ex)
            {
                ShowDbError(ex, "Loading the reports");
            }
        }
    }
}
