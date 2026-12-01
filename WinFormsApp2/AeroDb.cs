using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2
{
    // A flight row (shown in the "New booking" combo box)
    class DbFlight
    {
        public string No, From, To, Time;
        public int Price;
        public override string ToString()
        {
            return No + "   " + From + " \u2192 " + To + "   " + Time + "   $" + Price;
        }
    }

    // A free seat (row 0-7, column 0-5 -> label like "3C")
    class SeatItem
    {
        public int Row, Col;
        public string Label { get { return (Row + 1).ToString() + "ABCDEF"[Col]; } }
        public override string ToString() { return Label; }
    }

    // Data of a booking that is going to be saved
    class DbNewBooking
    {
        public string Reference, FlightNo;
        public int SeatRow, SeatCol, Price;
        public DateTime DepartureDate;
        public string FirstName, LastName, Passport, Phone, Email;
        public string PayMethod, PayDetail;
        public bool Paid;
    }

    // Thrown when somebody else already booked the seat (UNIQUE constraint UQ_Bookings_Seat)
    class SeatTakenException : Exception
    {
        public SeatTakenException(string message) : base(message) { }
    }

    // =====================================================
    //  All the database code of the project (ADO.NET, Microsoft.Data.SqlClient).
    //  Every query that uses a value from the user is PARAMETERIZED (@name).
    // =====================================================
    static class AeroDb
    {
        public const int Rows = 8, Cols = 6, Capacity = Rows * Cols;

        private const string Server = @"(localdb)\MSSQLLocalDB";
        public const string DatabaseName = "AeroBookDb";
        private const string Options = ";Integrated Security=True;Encrypt=False;TrustServerCertificate=True;Connect Timeout=15";
        public static readonly string ConnectionString = "Server=" + Server + ";Database=" + DatabaseName + Options;
        private static readonly string MasterConnectionString = "Server=" + Server + ";Database=master" + Options;

        private static readonly Random rng = new Random();

        // ---------------------------------------------------------------
        //  Setup: create the database, tables and sample data (first run)
        // ---------------------------------------------------------------
        public static void EnsureCreated()
        {
            // 1) create the database if it is missing (connect to master)
            using (var con = new SqlConnection(MasterConnectionString))
            using (var cmd = new SqlCommand(AeroDbScript.CreateDatabase, con))
            {
                con.Open();
                cmd.ExecuteNonQuery();
            }

            // 2) tables, keys and sample data (every batch checks if it is needed)
            using (var con = new SqlConnection(ConnectionString))
            {
                con.Open();
                foreach (string batch in AeroDbScript.Batches)
                {
                    using (var cmd = new SqlCommand(batch, con))
                    {
                        cmd.CommandTimeout = 120;
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        // Returns null when everything is fine, otherwise the error text
        public static string TryEnsureCreated()
        {
            try
            {
                EnsureCreated();
                return null;
            }
            catch (SqlException ex)
            {
                return ex.Message;
            }
        }

        // ---------------------------------------------------------------
        //  Helpers
        // ---------------------------------------------------------------
        public static string NewReference()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var sb = new System.Text.StringBuilder("AB-");
            for (int i = 0; i < 6; i++) sb.Append(chars[rng.Next(chars.Length)]);
            return sb.ToString();
        }

        // empty text -> SQL NULL
        private static object OrNull(string s)
        {
            return string.IsNullOrWhiteSpace(s) ? (object)DBNull.Value : s.Trim();
        }

        private static object Scalar(string sql)
        {
            using (var con = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand(sql, con))
            {
                con.Open();
                return cmd.ExecuteScalar();
            }
        }

        private static bool IsDuplicate(SqlException ex)
        {
            return ex.Number == 2627 || ex.Number == 2601;   // duplicate key / unique index
        }

        // ---------------------------------------------------------------
        //  Flights and seats  (SELECT + SqlDataReader.ExecuteReader)
        // ---------------------------------------------------------------
        public static List<DbFlight> GetFlights()
        {
            const string sql = "SELECT FlightNo, FromCity, ToCity, DepTime, Price FROM dbo.Flights ORDER BY FlightNo";
            var list = new List<DbFlight>();
            using (var con = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand(sql, con))
            {
                con.Open();
                using (SqlDataReader rd = cmd.ExecuteReader())
                {
                    while (rd.Read())
                        list.Add(new DbFlight
                        {
                            No = rd.GetString(0),
                            From = rd.GetString(1),
                            To = rd.GetString(2),
                            Time = rd.GetString(3).Trim(),
                            Price = rd.GetInt32(4)
                        });
                }
            }
            return list;
        }

        // The seats of a flight that are NOT booked yet
        public static List<SeatItem> GetFreeSeats(string flightNo)
        {
            const string sql = "SELECT SeatRow, SeatCol FROM dbo.Bookings WHERE FlightNo = @f";
            var taken = new bool[Rows, Cols];
            using (var con = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@f", SqlDbType.NVarChar, 10).Value = flightNo;
                con.Open();
                using (SqlDataReader rd = cmd.ExecuteReader())
                {
                    while (rd.Read()) taken[rd.GetByte(0), rd.GetByte(1)] = true;
                }
            }

            var free = new List<SeatItem>();
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    if (!taken[r, c]) free.Add(new SeatItem { Row = r, Col = c });
            return free;
        }

        // ---------------------------------------------------------------
        //  CREATE with a TRANSACTION
        //  passenger (insert/update) + booking + payment = ONE unit of work:
        //  if any step fails, everything is rolled back.
        // ---------------------------------------------------------------
        public static int CreateBooking(DbNewBooking b)
        {
            using (var con = new SqlConnection(ConnectionString))
            {
                con.Open();
                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        // Step 1: passenger (the passport is unique -> reuse the passenger if it exists)
                        int passengerId = UpsertPassenger(con, tx, b);

                        // Step 2: booking
                        int bookingId;
                        const string insBooking =
                            "INSERT INTO dbo.Bookings (Reference, FlightNo, SeatRow, SeatCol, PassengerId, DepartureDate, Price) " +
                            "OUTPUT INSERTED.BookingId " +
                            "VALUES (@ref, @flight, @row, @col, @pass, @date, @price)";
                        using (var cmd = new SqlCommand(insBooking, con, tx))
                        {
                            cmd.Parameters.Add("@ref", SqlDbType.NVarChar, 12).Value = b.Reference;
                            cmd.Parameters.Add("@flight", SqlDbType.NVarChar, 10).Value = b.FlightNo;
                            cmd.Parameters.Add("@row", SqlDbType.TinyInt).Value = (byte)b.SeatRow;
                            cmd.Parameters.Add("@col", SqlDbType.TinyInt).Value = (byte)b.SeatCol;
                            cmd.Parameters.Add("@pass", SqlDbType.Int).Value = passengerId;
                            cmd.Parameters.Add("@date", SqlDbType.Date).Value = b.DepartureDate.Date;
                            cmd.Parameters.Add("@price", SqlDbType.Int).Value = b.Price;
                            bookingId = (int)cmd.ExecuteScalar();
                        }

                        // Step 3: payment
                        const string insPayment =
                            "INSERT INTO dbo.Payments (BookingId, Method, Detail, Amount, IsPaid) " +
                            "VALUES (@id, @method, @detail, @amount, @paid)";
                        using (var cmd = new SqlCommand(insPayment, con, tx))
                        {
                            cmd.Parameters.Add("@id", SqlDbType.Int).Value = bookingId;
                            cmd.Parameters.Add("@method", SqlDbType.NVarChar, 30).Value = b.PayMethod;
                            cmd.Parameters.Add("@detail", SqlDbType.NVarChar, 40).Value = OrNull(b.PayDetail);
                            cmd.Parameters.Add("@amount", SqlDbType.Int).Value = b.Price;
                            cmd.Parameters.Add("@paid", SqlDbType.Bit).Value = b.Paid;
                            cmd.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return bookingId;
                    }
                    catch (SqlException ex)
                    {
                        if (tx.Connection != null) tx.Rollback();   // undo ALL the steps
                        if (IsDuplicate(ex) && ex.Message.Contains("UQ_Bookings_Seat"))
                            throw new SeatTakenException("This seat was just booked by someone else.");
                        throw;
                    }
                }
            }
        }

        private static int UpsertPassenger(SqlConnection con, SqlTransaction tx, DbNewBooking b)
        {
            object existing;
            using (var cmd = new SqlCommand("SELECT PassengerId FROM dbo.Passengers WHERE Passport = @p", con, tx))
            {
                cmd.Parameters.Add("@p", SqlDbType.NVarChar, 9).Value = b.Passport;
                existing = cmd.ExecuteScalar();
            }

            if (existing != null)
            {
                int id = Convert.ToInt32(existing);
                const string upd =
                    "UPDATE dbo.Passengers SET FirstName = @fn, LastName = @ln, Phone = @ph, Email = @em WHERE PassengerId = @id";
                using (var cmd = new SqlCommand(upd, con, tx))
                {
                    AddPassengerParams(cmd, b.FirstName, b.LastName, b.Phone, b.Email);
                    cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
                    cmd.ExecuteNonQuery();
                }
                return id;
            }

            const string ins =
                "INSERT INTO dbo.Passengers (FirstName, LastName, Passport, Phone, Email) " +
                "OUTPUT INSERTED.PassengerId VALUES (@fn, @ln, @pp, @ph, @em)";
            using (var cmd = new SqlCommand(ins, con, tx))
            {
                AddPassengerParams(cmd, b.FirstName, b.LastName, b.Phone, b.Email);
                cmd.Parameters.Add("@pp", SqlDbType.NVarChar, 9).Value = b.Passport;
                return (int)cmd.ExecuteScalar();
            }
        }

        private static void AddPassengerParams(SqlCommand cmd, string first, string last, string phone, string email)
        {
            cmd.Parameters.Add("@fn", SqlDbType.NVarChar, 30).Value = first;
            cmd.Parameters.Add("@ln", SqlDbType.NVarChar, 30).Value = last;
            cmd.Parameters.Add("@ph", SqlDbType.NVarChar, 18).Value = phone;
            cmd.Parameters.Add("@em", SqlDbType.NVarChar, 60).Value = OrNull(email);
        }

        // ---------------------------------------------------------------
        //  Disconnected access: SqlDataAdapter.Fill -> DataTable (search + filters)
        // ---------------------------------------------------------------
        public static void FillBookings(DataTable dt, string city, string method, string search)
        {
            const string sql =
                "SELECT b.BookingId, b.Reference, b.FlightNo, f.FromCity + N' -> ' + f.ToCity AS Route, " +
                "       CAST(b.SeatRow + 1 AS VARCHAR(3)) + CHAR(65 + b.SeatCol) AS Seat, " +
                "       p.FirstName, p.LastName, p.Passport, p.Phone, p.Email, " +
                "       pay.Method AS PayMethod, b.Price, pay.IsPaid, b.DepartureDate " +
                "FROM dbo.Bookings b " +
                "JOIN dbo.Flights f ON f.FlightNo = b.FlightNo " +
                "JOIN dbo.Passengers p ON p.PassengerId = b.PassengerId " +
                "JOIN dbo.Payments pay ON pay.BookingId = b.BookingId " +
                "WHERE (@city IS NULL OR f.FromCity = @city OR f.ToCity = @city) " +
                "  AND (@method IS NULL OR pay.Method = @method) " +
                "  AND (@like IS NULL OR b.Reference LIKE @like OR p.FirstName LIKE @like " +
                "       OR p.LastName LIKE @like OR p.Passport LIKE @like) " +
                "ORDER BY b.BookingId DESC";

            using (var con = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand(sql, con))
            using (var da = new SqlDataAdapter(cmd))
            {
                cmd.Parameters.Add("@city", SqlDbType.NVarChar, 40).Value = (object)city ?? DBNull.Value;
                cmd.Parameters.Add("@method", SqlDbType.NVarChar, 30).Value = (object)method ?? DBNull.Value;
                cmd.Parameters.Add("@like", SqlDbType.NVarChar, 80).Value =
                    string.IsNullOrWhiteSpace(search) ? (object)DBNull.Value : "%" + search.Trim() + "%";

                dt.Clear();
                da.Fill(dt);   // opens and closes the connection by itself
            }
        }

        // UPDATE (2 commands in one transaction). Returns the number of affected rows.
        public static int UpdateBooking(int bookingId, string first, string last, string passport,
                                        string phone, string email, DateTime depDate)
        {
            using (var con = new SqlConnection(ConnectionString))
            {
                con.Open();
                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        int rows = 0;

                        const string updPassenger =
                            "UPDATE dbo.Passengers SET FirstName = @fn, LastName = @ln, Passport = @pp, Phone = @ph, Email = @em " +
                            "WHERE PassengerId = (SELECT PassengerId FROM dbo.Bookings WHERE BookingId = @id)";
                        using (var cmd = new SqlCommand(updPassenger, con, tx))
                        {
                            AddPassengerParams(cmd, first, last, phone, email);
                            cmd.Parameters.Add("@pp", SqlDbType.NVarChar, 9).Value = passport;
                            cmd.Parameters.Add("@id", SqlDbType.Int).Value = bookingId;
                            rows += cmd.ExecuteNonQuery();
                        }

                        using (var cmd = new SqlCommand("UPDATE dbo.Bookings SET DepartureDate = @d WHERE BookingId = @id", con, tx))
                        {
                            cmd.Parameters.Add("@d", SqlDbType.Date).Value = depDate.Date;
                            cmd.Parameters.Add("@id", SqlDbType.Int).Value = bookingId;
                            rows += cmd.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return rows;
                    }
                    catch (SqlException)
                    {
                        if (tx.Connection != null) tx.Rollback();
                        throw;
                    }
                }
            }
        }

        // DELETE by primary key. Returns the number of affected rows (the payment is deleted by ON DELETE CASCADE).
        public static int DeleteBooking(int bookingId)
        {
            using (var con = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand("DELETE FROM dbo.Bookings WHERE BookingId = @id", con))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = bookingId;
                con.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        // ---------------------------------------------------------------
        //  Statistics (ExecuteScalar: count / sum / average / top) and chart data
        // ---------------------------------------------------------------
        public static int CountBookings()
        {
            return Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Bookings"));
        }

        public static int CountFlights()
        {
            return Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Flights"));
        }

        public static int PaidRevenue()
        {
            return Convert.ToInt32(Scalar("SELECT ISNULL(SUM(Amount), 0) FROM dbo.Payments WHERE IsPaid = 1"));
        }

        public static double AverageTicket()
        {
            return Convert.ToDouble(Scalar("SELECT ISNULL(AVG(CAST(Amount AS FLOAT)), 0) FROM dbo.Payments"));
        }

        public static int UnpaidCount()
        {
            return Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Payments WHERE IsPaid = 0"));
        }

        // The flight with the most bookings (null when there are no bookings)
        public static string TopFlight()
        {
            object r = Scalar("SELECT TOP 1 FlightNo FROM dbo.Bookings GROUP BY FlightNo ORDER BY COUNT(*) DESC, FlightNo");
            return r == null || r == DBNull.Value ? null : r.ToString();
        }

        // Occupancy (%) of the busiest flights, for the bar chart
        public static void GetBusiestFlights(int top, List<string> names, List<float> percents)
        {
            const string sql =
                "SELECT TOP (@top) FlightNo, COUNT(*) * 100.0 / @cap AS Pct " +
                "FROM dbo.Bookings GROUP BY FlightNo ORDER BY COUNT(*) DESC, FlightNo";
            using (var con = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@top", SqlDbType.Int).Value = top;
                cmd.Parameters.Add("@cap", SqlDbType.Int).Value = Capacity;
                con.Open();
                using (SqlDataReader rd = cmd.ExecuteReader())
                {
                    while (rd.Read())
                    {
                        names.Add(rd.GetString(0));
                        percents.Add(Convert.ToSingle(rd.GetDecimal(1), CultureInfo.InvariantCulture));
                    }
                }
            }
        }

        // ---------------------------------------------------------------
        //  Transaction demo: step 1 succeeds, step 2 FAILS -> Rollback
        // ---------------------------------------------------------------
        public static string DemoRollback()
        {
            int before = Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Passengers"));
            string error;

            using (var con = new SqlConnection(ConnectionString))
            {
                con.Open();
                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        int newId;
                        // Step 1 (works): insert a new passenger
                        using (var cmd = new SqlCommand(
                            "INSERT INTO dbo.Passengers (FirstName, LastName, Passport, Phone) " +
                            "OUTPUT INSERTED.PassengerId VALUES (N'Rollback', N'Demo', @pp, N'0000000000')", con, tx))
                        {
                            cmd.Parameters.Add("@pp", SqlDbType.NVarChar, 9).Value =
                                "RB" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
                            newId = (int)cmd.ExecuteScalar();
                        }

                        // Step 2 (fails): book a seat that is ALREADY booked -> UNIQUE violation
                        using (var cmd = new SqlCommand(
                            "INSERT INTO dbo.Bookings (Reference, FlightNo, SeatRow, SeatCol, PassengerId, DepartureDate, Price) " +
                            "SELECT TOP 1 N'RB-TEST', FlightNo, SeatRow, SeatCol, @pid, GETDATE(), Price FROM dbo.Bookings", con, tx))
                        {
                            cmd.Parameters.Add("@pid", SqlDbType.Int).Value = newId;
                            int rows = cmd.ExecuteNonQuery();
                            if (rows == 0)
                            {
                                tx.Rollback();
                                return "There are no bookings yet, so the demo cannot create a conflict.";
                            }
                        }

                        tx.Commit();   // not reached when step 2 fails
                        return "Unexpected: no error happened.";
                    }
                    catch (SqlException ex)
                    {
                        if (tx.Connection != null) tx.Rollback();
                        error = ex.Message;
                    }
                }
            }

            int after = Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Passengers"));
            return "Step 1 (insert a passenger) worked.\n" +
                   "Step 2 (book an already-booked seat) FAILED:\n" + error + "\n\n" +
                   "ROLLBACK done. Passengers before = " + before + ", after = " + after +
                   (before == after ? "  (nothing was saved)" : "  (unexpected!)");
        }
    }
}
