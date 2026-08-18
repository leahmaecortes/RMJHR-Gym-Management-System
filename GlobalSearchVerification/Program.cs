using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;
using RMJHR_Gym_Management_System.Services;

var databaseName = $"RMJHRGlobalSearchVerification_{Guid.NewGuid():N}";
var connectionString = $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";
var options = new DbContextOptionsBuilder<ApplicationDbContext>()
    .UseSqlServer(connectionString)
    .Options;

try
{
    using var db = new ApplicationDbContext(options);
    db.Database.Migrate();

    var monthly = db.MembershipTypes.Single(item => item.Name == "Monthly");
    var member = new Member
    {
        MemberCode = "MBR-0001",
        FirstName = "Leah",
        LastName = "Cortes",
        ContactNumber = "09170000001",
        MembershipType = monthly.Name,
        MembershipTypeId = monthly.Id,
        CurrentMembershipType = monthly,
        StartDate = new DateTime(2026, 8, 1),
        ExpirationDate = new DateTime(2026, 9, 1),
        IsActive = true
    };
    db.Members.Add(member);
    db.Equipment.Add(new Equipment
    {
        EquipmentId = "EQP-001",
        EquipmentName = "Barbell",
        Description = "Olympic barbell",
        CategoryId = 2,
        TotalQuantity = 20,
        AvailableQuantity = 20,
        Status = EquipmentStatuses.Active
    });
    db.Users.Add(new User
    {
        FullName = "Admin User",
        Username = "adminuser",
        Email = "adminuser@rmjhrgym.com",
        Password = "not-searched",
        Role = "Admin",
        IsActive = true
    });
    db.SaveChanges();

    db.Payments.Add(new Payment
    {
        MemberId = member.Id,
        Member = member,
        Amount = 500m,
        CashReceived = 500m,
        ChangeAmount = 0m,
        PaymentType = "Cash",
        MembershipTypeId = monthly.Id,
        MembershipType = monthly,
        MembershipTypeNameSnapshot = monthly.Name,
        PriceSnapshot = monthly.Price,
        PaymentDate = new DateTime(2026, 8, 17, 10, 0, 0),
        Status = "Paid",
        ProcessedByUserId = "Admin"
    });
    db.SaveChanges();

    var search = new GlobalSearchService(db);
    Require(search.Search("Leah", canSearchUsers: true).Results.Any(item => item.Type == "Members" && item.Id == "MBR-0001"), "Leah did not return the member.");
    Require(search.Search("MBR-0001", canSearchUsers: true).Results.Any(item => item.Type == "Members" && item.Id == "MBR-0001"), "MBR-0001 did not return the member.");
    Require(search.Search("Barbell", canSearchUsers: true).Results.Any(item => item.Type == "Equipment" && item.Id == "EQP-001"), "Barbell did not return equipment.");
    Require(search.Search("EQP-001", canSearchUsers: true).Results.Any(item => item.Type == "Equipment" && item.Id == "EQP-001"), "EQP-001 did not return equipment.");
    Require(search.Search("RCP-", canSearchUsers: true).Results.Any(item => item.Type == "Payments" && item.Id == "RCP-000001"), "RCP- did not return receipt results.");
    Require(!search.Search("asdfghxyz", canSearchUsers: true).Results.Any(), "Nonexistent text returned results.");
    Require(search.Search("adminuser", canSearchUsers: true).Results.Any(item => item.Type == "Users"), "Admin search did not return user results.");
    Require(!search.Search("adminuser", canSearchUsers: false).Results.Any(item => item.Type == "Users"), "Employee search returned unauthorized user results.");

    Console.WriteLine("All global search verification checks passed.");
}
finally
{
    using var cleanupDb = new ApplicationDbContext(options);
    cleanupDb.Database.EnsureDeleted();
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
