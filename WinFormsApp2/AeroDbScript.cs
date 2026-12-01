namespace WinFormsApp2
{
    // The SQL that builds the AeroBook database (tables, keys, sample data).
    // Same content as database.sql, split into batches (no GO) so that
    // ADO.NET (SqlCommand) can run them one by one.
    static class AeroDbScript
    {
        public const string CreateDatabase =
            @"IF DB_ID(N'AeroBookDb') IS NULL
    CREATE DATABASE AeroBookDb;";

        public static readonly string[] Batches =
        {
            // Flights
            @"IF OBJECT_ID(N'dbo.Flights', N'U') IS NULL
CREATE TABLE dbo.Flights (
    FlightNo  NVARCHAR(10) NOT NULL CONSTRAINT PK_Flights PRIMARY KEY,
    FromCity  NVARCHAR(40) NOT NULL,
    ToCity    NVARCHAR(40) NOT NULL,
    DepTime   CHAR(5)      NOT NULL,                          -- HH:mm
    Price     INT          NOT NULL CONSTRAINT CK_Flights_Price CHECK (Price > 0),
    CONSTRAINT CK_Flights_Cities CHECK (FromCity <> ToCity)
);",
            // Passengers
            @"IF OBJECT_ID(N'dbo.Passengers', N'U') IS NULL
CREATE TABLE dbo.Passengers (
    PassengerId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Passengers PRIMARY KEY,
    FirstName   NVARCHAR(30) NOT NULL,
    LastName    NVARCHAR(30) NOT NULL,
    Passport    NVARCHAR(9)  NOT NULL CONSTRAINT UQ_Passengers_Passport UNIQUE,
    Phone       NVARCHAR(18) NOT NULL,
    Email       NVARCHAR(60) NULL                              -- optional
);",
            // Bookings
            @"IF OBJECT_ID(N'dbo.Bookings', N'U') IS NULL
CREATE TABLE dbo.Bookings (
    BookingId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Bookings PRIMARY KEY,
    Reference     NVARCHAR(12) NOT NULL CONSTRAINT UQ_Bookings_Reference UNIQUE,
    FlightNo      NVARCHAR(10) NOT NULL CONSTRAINT FK_Bookings_Flights    REFERENCES dbo.Flights(FlightNo),
    SeatRow       TINYINT      NOT NULL CONSTRAINT CK_Bookings_SeatRow CHECK (SeatRow BETWEEN 0 AND 7),
    SeatCol       TINYINT      NOT NULL CONSTRAINT CK_Bookings_SeatCol CHECK (SeatCol BETWEEN 0 AND 5),
    PassengerId   INT          NOT NULL CONSTRAINT FK_Bookings_Passengers REFERENCES dbo.Passengers(PassengerId),
    DepartureDate DATE         NOT NULL,
    Price         INT          NOT NULL CONSTRAINT CK_Bookings_Price CHECK (Price > 0),
    CreatedAt     DATETIME2(0) NOT NULL CONSTRAINT DF_Bookings_CreatedAt DEFAULT SYSDATETIME(),
    CONSTRAINT UQ_Bookings_Seat UNIQUE (FlightNo, SeatRow, SeatCol)   -- a seat can be booked only once
);",
            // Payments
            @"IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
CREATE TABLE dbo.Payments (
    PaymentId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
    BookingId INT          NOT NULL CONSTRAINT UQ_Payments_Booking UNIQUE
                                    CONSTRAINT FK_Payments_Bookings REFERENCES dbo.Bookings(BookingId) ON DELETE CASCADE,
    Method    NVARCHAR(30) NOT NULL,
    Detail    NVARCHAR(40) NULL,
    Amount    INT          NOT NULL CONSTRAINT CK_Payments_Amount CHECK (Amount > 0),
    IsPaid    BIT          NOT NULL
);",
            // Indexes
            @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Bookings_PassengerId' AND object_id = OBJECT_ID(N'dbo.Bookings'))
    CREATE INDEX IX_Bookings_PassengerId ON dbo.Bookings (PassengerId);",
            // Sample flights (7 cities x 6 routes x 4 flights)
            @"IF NOT EXISTS (SELECT 1 FROM dbo.Flights)
    INSERT INTO dbo.Flights (FlightNo, FromCity, ToCity, DepTime, Price) VALUES
        (N'MS110', N'Cairo', N'Alexandria', '07:15', 75),
        (N'MS111', N'Cairo', N'Alexandria', '11:30', 85),
        (N'MS112', N'Cairo', N'Alexandria', '15:45', 95),
        (N'MS113', N'Cairo', N'Alexandria', '20:00', 105),
        (N'MS120', N'Cairo', N'Dubai', '08:30', 265),
        (N'MS121', N'Cairo', N'Dubai', '12:45', 295),
        (N'MS122', N'Cairo', N'Dubai', '16:00', 330),
        (N'MS123', N'Cairo', N'Dubai', '21:15', 370),
        (N'MS130', N'Cairo', N'London', '06:45', 360),
        (N'MS131', N'Cairo', N'London', '10:00', 405),
        (N'MS132', N'Cairo', N'London', '14:15', 450),
        (N'MS133', N'Cairo', N'London', '19:30', 505),
        (N'MS140', N'Cairo', N'Riyadh', '07:00', 200),
        (N'MS141', N'Cairo', N'Riyadh', '11:15', 225),
        (N'MS142', N'Cairo', N'Riyadh', '15:30', 250),
        (N'MS143', N'Cairo', N'Riyadh', '20:45', 280),
        (N'MS150', N'Cairo', N'Paris', '08:15', 335),
        (N'MS151', N'Cairo', N'Paris', '12:30', 375),
        (N'MS152', N'Cairo', N'Paris', '16:45', 420),
        (N'MS153', N'Cairo', N'Paris', '21:00', 470),
        (N'MS160', N'Cairo', N'Istanbul', '06:30', 165),
        (N'MS161', N'Cairo', N'Istanbul', '10:45', 185),
        (N'MS162', N'Cairo', N'Istanbul', '14:00', 205),
        (N'MS163', N'Cairo', N'Istanbul', '19:15', 230),
        (N'MS200', N'Alexandria', N'Cairo', '07:30', 75),
        (N'MS201', N'Alexandria', N'Cairo', '11:45', 85),
        (N'MS202', N'Alexandria', N'Cairo', '15:00', 95),
        (N'MS203', N'Alexandria', N'Cairo', '20:15', 105),
        (N'MS220', N'Alexandria', N'Dubai', '06:00', 280),
        (N'MS221', N'Alexandria', N'Dubai', '10:15', 315),
        (N'MS222', N'Alexandria', N'Dubai', '14:30', 350),
        (N'MS223', N'Alexandria', N'Dubai', '19:45', 390),
        (N'MS230', N'Alexandria', N'London', '07:15', 345),
        (N'MS231', N'Alexandria', N'London', '11:30', 385),
        (N'MS232', N'Alexandria', N'London', '15:45', 430),
        (N'MS233', N'Alexandria', N'London', '20:00', 485),
        (N'MS240', N'Alexandria', N'Riyadh', '08:30', 215),
        (N'MS241', N'Alexandria', N'Riyadh', '12:45', 240),
        (N'MS242', N'Alexandria', N'Riyadh', '16:00', 270),
        (N'MS243', N'Alexandria', N'Riyadh', '21:15', 300),
        (N'MS250', N'Alexandria', N'Paris', '06:45', 320),
        (N'MS251', N'Alexandria', N'Paris', '10:00', 360),
        (N'MS252', N'Alexandria', N'Paris', '14:15', 400),
        (N'MS253', N'Alexandria', N'Paris', '19:30', 450),
        (N'MS260', N'Alexandria', N'Istanbul', '07:00', 155),
        (N'MS261', N'Alexandria', N'Istanbul', '11:15', 175),
        (N'MS262', N'Alexandria', N'Istanbul', '15:30', 195),
        (N'MS263', N'Alexandria', N'Istanbul', '20:45', 215),
        (N'MS300', N'Dubai', N'Cairo', '08:00', 265),
        (N'MS301', N'Dubai', N'Cairo', '12:15', 295),
        (N'MS302', N'Dubai', N'Cairo', '16:30', 330),
        (N'MS303', N'Dubai', N'Cairo', '21:45', 370),
        (N'MS310', N'Dubai', N'Alexandria', '06:15', 280),
        (N'MS311', N'Dubai', N'Alexandria', '10:30', 315),
        (N'MS312', N'Dubai', N'Alexandria', '14:45', 350),
        (N'MS313', N'Dubai', N'Alexandria', '19:00', 390),
        (N'MS330', N'Dubai', N'London', '08:45', 525),
        (N'MS331', N'Dubai', N'London', '12:00', 590),
        (N'MS332', N'Dubai', N'London', '16:15', 655),
        (N'MS333', N'Dubai', N'London', '21:30', 735),
        (N'MS340', N'Dubai', N'Riyadh', '06:00', 135),
        (N'MS341', N'Dubai', N'Riyadh', '10:15', 150),
        (N'MS342', N'Dubai', N'Riyadh', '14:30', 170),
        (N'MS343', N'Dubai', N'Riyadh', '19:45', 190),
        (N'MS350', N'Dubai', N'Paris', '07:15', 505),
        (N'MS351', N'Dubai', N'Paris', '11:30', 565),
        (N'MS352', N'Dubai', N'Paris', '15:45', 630),
        (N'MS353', N'Dubai', N'Paris', '20:00', 705),
        (N'MS360', N'Dubai', N'Istanbul', '08:30', 315),
        (N'MS361', N'Dubai', N'Istanbul', '12:45', 355),
        (N'MS362', N'Dubai', N'Istanbul', '16:00', 395),
        (N'MS363', N'Dubai', N'Istanbul', '21:15', 440),
        (N'MS400', N'London', N'Cairo', '06:30', 360),
        (N'MS401', N'London', N'Cairo', '10:45', 405),
        (N'MS402', N'London', N'Cairo', '14:00', 450),
        (N'MS403', N'London', N'Cairo', '19:15', 505),
        (N'MS410', N'London', N'Alexandria', '07:45', 345),
        (N'MS411', N'London', N'Alexandria', '11:00', 385),
        (N'MS412', N'London', N'Alexandria', '15:15', 430),
        (N'MS413', N'London', N'Alexandria', '20:30', 485),
        (N'MS420', N'London', N'Dubai', '08:00', 525),
        (N'MS421', N'London', N'Dubai', '12:15', 590),
        (N'MS422', N'London', N'Dubai', '16:30', 655),
        (N'MS423', N'London', N'Dubai', '21:45', 735),
        (N'MS440', N'London', N'Riyadh', '07:30', 480),
        (N'MS441', N'London', N'Riyadh', '11:45', 540),
        (N'MS442', N'London', N'Riyadh', '15:00', 600),
        (N'MS443', N'London', N'Riyadh', '20:15', 670),
        (N'MS450', N'London', N'Paris', '08:45', 90),
        (N'MS451', N'London', N'Paris', '12:00', 100),
        (N'MS452', N'London', N'Paris', '16:15', 110),
        (N'MS453', N'London', N'Paris', '21:30', 125),
        (N'MS460', N'London', N'Istanbul', '06:00', 275),
        (N'MS461', N'London', N'Istanbul', '10:15', 310),
        (N'MS462', N'London', N'Istanbul', '14:30', 345),
        (N'MS463', N'London', N'Istanbul', '19:45', 385),
        (N'MS500', N'Riyadh', N'Cairo', '07:00', 200),
        (N'MS501', N'Riyadh', N'Cairo', '11:15', 225),
        (N'MS502', N'Riyadh', N'Cairo', '15:30', 250),
        (N'MS503', N'Riyadh', N'Cairo', '20:45', 280),
        (N'MS510', N'Riyadh', N'Alexandria', '08:15', 215),
        (N'MS511', N'Riyadh', N'Alexandria', '12:30', 240),
        (N'MS512', N'Riyadh', N'Alexandria', '16:45', 270),
        (N'MS513', N'Riyadh', N'Alexandria', '21:00', 300),
        (N'MS520', N'Riyadh', N'Dubai', '06:30', 135),
        (N'MS521', N'Riyadh', N'Dubai', '10:45', 150),
        (N'MS522', N'Riyadh', N'Dubai', '14:00', 170),
        (N'MS523', N'Riyadh', N'Dubai', '19:15', 190),
        (N'MS530', N'Riyadh', N'London', '07:45', 480),
        (N'MS531', N'Riyadh', N'London', '11:00', 540),
        (N'MS532', N'Riyadh', N'London', '15:15', 600),
        (N'MS533', N'Riyadh', N'London', '20:30', 670),
        (N'MS550', N'Riyadh', N'Paris', '06:15', 460),
        (N'MS551', N'Riyadh', N'Paris', '10:30', 515),
        (N'MS552', N'Riyadh', N'Paris', '14:45', 575),
        (N'MS553', N'Riyadh', N'Paris', '19:00', 645),
        (N'MS560', N'Riyadh', N'Istanbul', '07:30', 270),
        (N'MS561', N'Riyadh', N'Istanbul', '11:45', 300),
        (N'MS562', N'Riyadh', N'Istanbul', '15:00', 340),
        (N'MS563', N'Riyadh', N'Istanbul', '20:15', 380),
        (N'MS600', N'Paris', N'Cairo', '08:30', 335),
        (N'MS601', N'Paris', N'Cairo', '12:45', 375),
        (N'MS602', N'Paris', N'Cairo', '16:00', 420),
        (N'MS603', N'Paris', N'Cairo', '21:15', 470),
        (N'MS610', N'Paris', N'Alexandria', '06:45', 320),
        (N'MS611', N'Paris', N'Alexandria', '10:00', 360),
        (N'MS612', N'Paris', N'Alexandria', '14:15', 400),
        (N'MS613', N'Paris', N'Alexandria', '19:30', 450),
        (N'MS620', N'Paris', N'Dubai', '07:00', 505),
        (N'MS621', N'Paris', N'Dubai', '11:15', 565),
        (N'MS622', N'Paris', N'Dubai', '15:30', 630),
        (N'MS623', N'Paris', N'Dubai', '20:45', 705),
        (N'MS630', N'Paris', N'London', '08:15', 90),
        (N'MS631', N'Paris', N'London', '12:30', 100),
        (N'MS632', N'Paris', N'London', '16:45', 110),
        (N'MS633', N'Paris', N'London', '21:00', 125),
        (N'MS640', N'Paris', N'Riyadh', '06:30', 460),
        (N'MS641', N'Paris', N'Riyadh', '10:45', 515),
        (N'MS642', N'Paris', N'Riyadh', '14:00', 575),
        (N'MS643', N'Paris', N'Riyadh', '19:15', 645),
        (N'MS660', N'Paris', N'Istanbul', '08:00', 250),
        (N'MS661', N'Paris', N'Istanbul', '12:15', 280),
        (N'MS662', N'Paris', N'Istanbul', '16:30', 310),
        (N'MS663', N'Paris', N'Istanbul', '21:45', 350),
        (N'MS700', N'Istanbul', N'Cairo', '06:00', 165),
        (N'MS701', N'Istanbul', N'Cairo', '10:15', 185),
        (N'MS702', N'Istanbul', N'Cairo', '14:30', 205),
        (N'MS703', N'Istanbul', N'Cairo', '19:45', 230),
        (N'MS710', N'Istanbul', N'Alexandria', '07:15', 155),
        (N'MS711', N'Istanbul', N'Alexandria', '11:30', 175),
        (N'MS712', N'Istanbul', N'Alexandria', '15:45', 195),
        (N'MS713', N'Istanbul', N'Alexandria', '20:00', 215),
        (N'MS720', N'Istanbul', N'Dubai', '08:30', 315),
        (N'MS721', N'Istanbul', N'Dubai', '12:45', 355),
        (N'MS722', N'Istanbul', N'Dubai', '16:00', 395),
        (N'MS723', N'Istanbul', N'Dubai', '21:15', 440),
        (N'MS730', N'Istanbul', N'London', '06:45', 275),
        (N'MS731', N'Istanbul', N'London', '10:00', 310),
        (N'MS732', N'Istanbul', N'London', '14:15', 345),
        (N'MS733', N'Istanbul', N'London', '19:30', 385),
        (N'MS740', N'Istanbul', N'Riyadh', '07:00', 270),
        (N'MS741', N'Istanbul', N'Riyadh', '11:15', 300),
        (N'MS742', N'Istanbul', N'Riyadh', '15:30', 340),
        (N'MS743', N'Istanbul', N'Riyadh', '20:45', 380),
        (N'MS750', N'Istanbul', N'Paris', '08:15', 250),
        (N'MS751', N'Istanbul', N'Paris', '12:30', 280),
        (N'MS752', N'Istanbul', N'Paris', '16:45', 310),
        (N'MS753', N'Istanbul', N'Paris', '21:00', 350);",
            // Sample passengers
            @"IF NOT EXISTS (SELECT 1 FROM dbo.Passengers)
    INSERT INTO dbo.Passengers (FirstName, LastName, Passport, Phone, Email) VALUES
        (N'Ahmed', N'Hassan', N'A1000001', N'01002000001', N'ahmed.hassan@example.com'),
        (N'Mohamed', N'Ali', N'A1000002', N'01002000002', N'mohamed.ali@example.com'),
        (N'Mahmoud', N'Saeed', N'A1000003', N'01002000003', N'mahmoud.saeed@example.com'),
        (N'Omar', N'Khaled', N'A1000004', N'01002000004', NULL),
        (N'Youssef', N'Adel', N'A1000005', N'01002000005', N'youssef.adel@example.com'),
        (N'Karim', N'Nabil', N'A1000006', N'01002000006', N'karim.nabil@example.com'),
        (N'Hany', N'Fathy', N'A1000007', N'01002000007', N'hany.fathy@example.com'),
        (N'Tarek', N'Samir', N'A1000008', N'01002000008', NULL),
        (N'Sara', N'Mostafa', N'A1000009', N'01002000009', N'sara.mostafa@example.com'),
        (N'Mona', N'Ibrahim', N'A1000010', N'01002000010', N'mona.ibrahim@example.com'),
        (N'Nour', N'Hamdy', N'A1000011', N'01002000011', N'nour.hamdy@example.com'),
        (N'Heba', N'Gamal', N'A1000012', N'01002000012', NULL),
        (N'Laila', N'Farouk', N'A1000013', N'01002000013', N'laila.farouk@example.com'),
        (N'Rania', N'Sherif', N'A1000014', N'01002000014', N'rania.sherif@example.com'),
        (N'Salma', N'Ashraf', N'A1000015', N'01002000015', N'salma.ashraf@example.com'),
        (N'Yara', N'Magdy', N'A1000016', N'01002000016', NULL),
        (N'Hossam', N'Reda', N'A1000017', N'01002000017', N'hossam.reda@example.com'),
        (N'Amr', N'Tawfik', N'A1000018', N'01002000018', N'amr.tawfik@example.com'),
        (N'Dina', N'Wael', N'A1000019', N'01002000019', N'dina.wael@example.com'),
        (N'Mariam', N'Essam', N'A1000020', N'01002000020', NULL);",
            // Sample bookings + payments (about 20% of the seats are already booked)
            @"IF NOT EXISTS (SELECT 1 FROM dbo.Bookings)
BEGIN
    DECLARE @PassengerCount INT = (SELECT COUNT(*) FROM dbo.Passengers);

    ;WITH Seats AS (
        SELECT r.n AS SeatRow, c.n AS SeatCol
        FROM (VALUES (0),(1),(2),(3),(4),(5),(6),(7)) AS r(n)
        CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5)) AS c(n)
    ),
    P AS (
        SELECT PassengerId, ROW_NUMBER() OVER (ORDER BY PassengerId) - 1 AS k
        FROM dbo.Passengers
    )
    INSERT INTO dbo.Bookings (Reference, FlightNo, SeatRow, SeatCol, PassengerId, DepartureDate, Price)
    SELECT 'SD-' + RIGHT('000000' + CAST(ROW_NUMBER() OVER (ORDER BY f.FlightNo, s.SeatRow, s.SeatCol) AS VARCHAR(10)), 6),
           f.FlightNo, s.SeatRow, s.SeatCol, P.PassengerId,
           DATEADD(DAY, 3 + ABS(CHECKSUM(f.FlightNo)) % 25, CAST(GETDATE() AS DATE)),
           f.Price
    FROM dbo.Flights AS f
    CROSS JOIN Seats AS s
    JOIN P ON P.k = ABS(CHECKSUM(f.FlightNo, s.SeatRow, s.SeatCol, 7)) % @PassengerCount
    WHERE ABS(CHECKSUM(f.FlightNo, s.SeatRow, s.SeatCol)) % 100 < 20;

    INSERT INTO dbo.Payments (BookingId, Method, Detail, Amount, IsPaid)
    SELECT b.BookingId,
           CASE b.BookingId % 3 WHEN 0 THEN N'Credit / Debit card' WHEN 1 THEN N'Mobile wallet' ELSE N'Cash at airport' END,
           CASE b.BookingId % 3 WHEN 0 THEN N'ending 4242' WHEN 1 THEN N'01000000000' ELSE NULL END,
           b.Price,
           CASE WHEN b.BookingId % 3 = 2 THEN 0 ELSE 1 END
    FROM dbo.Bookings AS b;
END",
        };
    }
}
