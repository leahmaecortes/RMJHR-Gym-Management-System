using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RJHMR_Gym_Management_System.Data;
using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Services;

public sealed class MembershipService : IMembershipService
{
    private const string GymName = "RJHMR GYM MANAGEMENT";
    private const string DefaultPaymentStatus = "Paid";
    private const string DefaultPaymentType = "Cash";
    private const int NearExpiryDays = 7;
    private readonly ApplicationDbContext _db;
    private readonly ILogger<MembershipService> _logger;

    public MembershipService(ApplicationDbContext db, ILogger<MembershipService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public IReadOnlyList<MembershipTypeSummary> GetMembershipTypes(string? searchTerm = null, string? statusFilter = null, string? categoryFilter = null, string? sortBy = null)
    {
        var query = _db.MembershipTypes.AsNoTracking().AsQueryable();
        var normalizedSearch = searchTerm?.Trim();
        if (!string.IsNullOrWhiteSpace(normalizedSearch))
        {
            query = query.Where(item => item.Name.Contains(normalizedSearch) || (item.Description ?? string.Empty).Contains(normalizedSearch));
        }

        if (statusFilter == "Active") query = query.Where(item => item.IsActive);
        if (statusFilter == "Inactive") query = query.Where(item => !item.IsActive);
        if (MembershipPlanCategories.All.Contains(categoryFilter ?? string.Empty)) query = query.Where(item => item.PlanCategory == categoryFilter);

        query = sortBy switch
        {
            "price" => query.OrderBy(item => item.Price).ThenBy(item => item.Name),
            "duration" => query.OrderBy(item => item.DurationUnit).ThenBy(item => item.DurationValue).ThenBy(item => item.Name),
            _ => query.OrderBy(item => item.PlanCategory == MembershipPlanCategories.WalkIn ? 0 : 1).ThenBy(item => item.Name)
        };

        return query.Select(item => new MembershipTypeSummary(
                item.Id,
                item.Name,
                item.Description ?? string.Empty,
                item.PlanCategory,
                item.Price,
                item.DurationValue,
                item.DurationUnit,
                item.IsSubscription,
                item.IsActive,
                item.MemberMemberships.Count(membership => membership.IsActive && membership.Status != MembershipStatuses.Cancelled),
                !item.MemberMemberships.Any() && !_db.Members.Any(member => member.MembershipTypeId == item.Id) && !_db.Payments.Any(payment => payment.MembershipTypeId == item.Id),
                item.RowVersion ?? Array.Empty<byte>()))
            .ToList();
    }

    public IReadOnlyList<MembershipTypeSummary> GetActiveMembershipTypes() => GetMembershipTypes(statusFilter: "Active");

    public IReadOnlyList<MembershipTypeSummary> GetActiveSubscriptionMembershipTypes() => GetMembershipTypes(statusFilter: "Active").Where(item => item.PlanCategory == MembershipPlanCategories.Subscription).ToList();

    public MembershipTypeSummary? GetMembershipType(int id) => GetMembershipTypes().SingleOrDefault(item => item.Id == id);

    public MembershipOperationResult AddMembershipType(MembershipTypeForm form, string? userName)
    {
        var validation = ValidateMembershipType(form);
        if (validation.Count > 0) return MembershipOperationResult.Fail(validation);
        if (!string.Equals(form.PlanCategory, MembershipPlanCategories.Subscription, StringComparison.OrdinalIgnoreCase))
            return MembershipOperationResult.Fail("Only subscription membership types can be created here.", "PlanCategory");

        var normalizedName = form.Name.Trim();
        if (NameExists(normalizedName)) return MembershipOperationResult.Fail("A membership type with this name already exists.", "Name");

        var item = new MembershipType
        {
            Name = normalizedName,
            Description = NormalizeOptional(form.Description),
            PlanCategory = MembershipPlanCategories.Subscription,
            Price = decimal.Round(form.Price, 2),
            DurationValue = form.DurationValue,
            DurationUnit = form.DurationUnit,
            IsSubscription = true,
            IsActive = form.IsActive,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedByUserId = UserName(userName),
            UpdatedByUserId = UserName(userName)
        };

        _db.MembershipTypes.Add(item);
        _db.SaveChanges();
        return MembershipOperationResult.Ok("Membership type added successfully.", ToSummary(item));
    }

    public MembershipOperationResult UpdateMembershipType(MembershipTypeForm form, string? userName)
    {
        var validation = ValidateMembershipType(form);
        if (validation.Count > 0) return MembershipOperationResult.Fail(validation);

        var item = _db.MembershipTypes.SingleOrDefault(type => type.Id == form.Id);
        if (item is null) return MembershipOperationResult.Fail("The selected membership type was not found.");
        if (item.PlanCategory == MembershipPlanCategories.WalkIn) return MembershipOperationResult.Fail("Walk-In is managed separately as a fixed system option.");
        if (!string.Equals(form.PlanCategory, MembershipPlanCategories.Subscription, StringComparison.OrdinalIgnoreCase))
            return MembershipOperationResult.Fail("Only subscription membership types can be updated here.", "PlanCategory");
        if (!string.IsNullOrWhiteSpace(form.RowVersion)) _db.Entry(item).Property(type => type.RowVersion).OriginalValue = Convert.FromBase64String(form.RowVersion);

        var normalizedName = form.Name.Trim();
        if (NameExists(normalizedName, form.Id)) return MembershipOperationResult.Fail("A membership type with this name already exists.", "Name");

        item.Name = normalizedName;
        item.Description = NormalizeOptional(form.Description);
        item.PlanCategory = MembershipPlanCategories.Subscription;
        item.Price = decimal.Round(form.Price, 2);
        item.DurationValue = form.DurationValue;
        item.DurationUnit = form.DurationUnit;
        item.IsSubscription = true;
        item.IsActive = form.IsActive;
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedByUserId = UserName(userName);

        try
        {
            _db.SaveChanges();
            return MembershipOperationResult.Ok("Membership type updated successfully.", ToSummary(item));
        }
        catch (DbUpdateConcurrencyException)
        {
            return MembershipOperationResult.Fail("The selected membership type was updated. Review the current price and try again.");
        }
    }

    public MembershipOperationResult UpdateWalkInRate(WalkInRateForm form, string? userName)
    {
        var errors = new Dictionary<string, string[]>();
        if (form.Id <= 0) errors["Id"] = ["The fixed Walk-In membership was not found."]; 
        if (form.Price <= 0) errors["Price"] = ["Price must be greater than zero."];
        if (errors.Count > 0) return MembershipOperationResult.Fail(errors);

        var item = _db.MembershipTypes.SingleOrDefault(type => type.Id == form.Id);
        if (item is null) return MembershipOperationResult.Fail("The fixed Walk-In membership was not found.");
        if (!string.Equals(item.PlanCategory, MembershipPlanCategories.WalkIn, StringComparison.OrdinalIgnoreCase))
            return MembershipOperationResult.Fail("Walk-In is managed separately as a fixed system option.");
        if (!string.IsNullOrWhiteSpace(form.RowVersion)) _db.Entry(item).Property(type => type.RowVersion).OriginalValue = Convert.FromBase64String(form.RowVersion);

        item.Name = "Walk-In";
        item.Description = "Single-day gym access";
        item.PlanCategory = MembershipPlanCategories.WalkIn;
        item.Price = decimal.Round(form.Price, 2);
        item.DurationValue = 1;
        item.DurationUnit = MembershipDurationUnits.Day;
        item.IsSubscription = false;
        item.IsActive = form.IsActive;
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedByUserId = UserName(userName);

        try
        {
            _db.SaveChanges();
            return MembershipOperationResult.Ok("Walk-In rate updated successfully.", ToSummary(item));
        }
        catch (DbUpdateConcurrencyException)
        {
            return MembershipOperationResult.Fail("The Walk-In rate was updated. Review the current rate and try again.");
        }
    }

    public MembershipOperationResult SetMembershipTypeActive(int id, bool isActive, string? rowVersion, string? userName)
    {
        var item = _db.MembershipTypes.SingleOrDefault(type => type.Id == id);
        if (item is null) return MembershipOperationResult.Fail("The selected membership type was not found.");
        if (!string.IsNullOrWhiteSpace(rowVersion)) _db.Entry(item).Property(type => type.RowVersion).OriginalValue = Convert.FromBase64String(rowVersion);

        item.IsActive = isActive;
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedByUserId = UserName(userName);

        try
        {
            _db.SaveChanges();
            return MembershipOperationResult.Ok(isActive ? "Membership type activated." : "Membership type deactivated.", ToSummary(item));
        }
        catch (DbUpdateConcurrencyException)
        {
            return MembershipOperationResult.Fail("The selected membership type was updated. Review the current price and try again.");
        }
    }

    public MembershipOperationResult DeleteMembershipType(int id)
    {
        var item = _db.MembershipTypes.SingleOrDefault(type => type.Id == id);
        if (item is null) return MembershipOperationResult.Fail("The selected membership type was not found.");
        if (item.PlanCategory == MembershipPlanCategories.WalkIn) return MembershipOperationResult.Fail("Walk-In is managed separately as a fixed system option.");
        if (_db.MemberMemberships.Any(membership => membership.MembershipTypeId == id) || _db.Members.Any(member => member.MembershipTypeId == id) || _db.Payments.Any(payment => payment.MembershipTypeId == id))
            return MembershipOperationResult.Fail("This membership type is already in use and cannot be deleted. Deactivate it instead.");

        _db.MembershipTypes.Remove(item);
        _db.SaveChanges();
        return MembershipOperationResult.Ok("Membership type deleted successfully.");
    }

    public MembershipDashboard GetDashboard(string? memberSearch = null, int? membershipTypeId = null, string? statusFilter = null)
    {
        UpdateComputedStatuses();

        var query = _db.Members
            .AsNoTracking()
            .Include(member => member.CurrentMembership)
                .ThenInclude(membership => membership!.MembershipType)
            .Where(member => member.CurrentMembership == null || member.CurrentMembership.Status != MembershipStatuses.Cancelled)
            .AsQueryable();

        var normalizedSearch = memberSearch?.Trim();
        if (!string.IsNullOrWhiteSpace(normalizedSearch))
        {
            query = query.Where(member => member.MemberCode.Contains(normalizedSearch) || member.FirstName.Contains(normalizedSearch) || member.LastName.Contains(normalizedSearch) || member.MembershipType.Contains(normalizedSearch));
        }

        if (membershipTypeId is > 0) query = query.Where(member => member.MembershipTypeId == membershipTypeId);
        if (!string.IsNullOrWhiteSpace(statusFilter))
        {
            query = statusFilter switch
            {
                MembershipPlanCategories.WalkIn => query.Where(member => member.CurrentMembership != null && member.CurrentMembership.MembershipType != null && member.CurrentMembership.MembershipType.PlanCategory == MembershipPlanCategories.WalkIn),
                MembershipPlanCategories.Subscription => query.Where(member => member.CurrentMembership != null && member.CurrentMembership.MembershipType != null && member.CurrentMembership.MembershipType.PlanCategory == MembershipPlanCategories.Subscription),
                _ => query.Where(member => member.CurrentMembership != null && member.CurrentMembership.Status == statusFilter)
            };
        }

        var memberRows = query
            .OrderByDescending(member => member.Id)
            .ToList();
        var currentMembershipIds = memberRows
            .Select(member => member.CurrentMembership?.Id)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .ToList();
        var paidByMembership = currentMembershipIds.Count == 0
            ? new Dictionary<long, decimal>()
            : _db.Payments
                .AsNoTracking()
                .Where(payment => payment.MemberMembershipId.HasValue && currentMembershipIds.Contains(payment.MemberMembershipId.Value) && payment.Status != "Voided")
                .GroupBy(payment => payment.MemberMembershipId!.Value)
                .Select(group => new { MemberMembershipId = group.Key, TotalPaid = group.Sum(payment => payment.Amount) })
                .ToDictionary(item => item.MemberMembershipId, item => item.TotalPaid);
        var members = memberRows
            .Select(member => ToMemberSummary(member, paidByMembership))
            .ToList();

        var totalMembers = members.Count;
        var activeMembers = members.Count(member => member.Status == MembershipStatuses.Active);
        var nearExpiryMembers = members.Count(member => member.Status == MembershipStatuses.NearExpiry);
        var expiredMembers = members.Count(member => member.Status == MembershipStatuses.Expired || member.Status == MembershipStatuses.WalkInCompleted);
        var walkInMembers = members.Count(member => member.PlanCategory == MembershipPlanCategories.WalkIn);
        var subscriptionMembers = members.Count(member => member.PlanCategory == MembershipPlanCategories.Subscription);

        var today = DateTime.Today;
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var payments = _db.Payments.AsNoTracking().Include(payment => payment.Member).ToList();

        return new MembershipDashboard(
            members,
            GetMembershipTypes(),
            totalMembers,
            activeMembers,
            nearExpiryMembers,
            expiredMembers,
            walkInMembers,
            subscriptionMembers,
            payments.Where(payment => payment.PaymentDate.Date == today && payment.Status != "Voided").Sum(payment => payment.Amount),
            payments.Where(payment => payment.PaymentDate >= monthStart && payment.Status != "Voided").Sum(payment => payment.Amount),
            payments.OrderByDescending(payment => payment.PaymentDate).Take(5).Select(payment => new MembershipPaymentSummary(
                payment.Member is null ? "Unknown Member" : $"{payment.Member.FirstName} {payment.Member.LastName}".Trim(),
                payment.PaymentDate.ToString("MMM d, yyyy"),
                payment.PaymentType,
                payment.Amount,
                payment.Status)).ToList(),
            BuildWeeklyAttendance());
    }

    public MemberDetailsSummary? GetMemberDetails(int id)
    {
        var member = _db.Members
            .AsNoTracking()
            .Include(item => item.CurrentMembership)
                .ThenInclude(membership => membership!.MembershipType)
            .SingleOrDefault(item => item.Id == id);
        if (member is null || member.CurrentMembership?.Status == MembershipStatuses.Cancelled) return null;

        var current = member.CurrentMembership;
        var payments = current is null
            ? new List<Payment>()
            : _db.Payments
                .AsNoTracking()
                .Where(payment => payment.MemberMembershipId == current.Id && payment.Status != "Voided")
                .OrderByDescending(payment => payment.PaymentDate)
                .ToList();
        var latestPayment = payments.FirstOrDefault();
        var amountPaid = payments.Sum(payment => payment.Amount);

        return new MemberDetailsSummary(
            member.Id,
            member.MemberCode,
            member.FirstName,
            member.LastName,
            $"{member.FirstName} {member.LastName}".Trim(),
            member.Gender,
            member.BirthDate,
            member.ContactNumber,
            member.Address,
            current?.MembershipTypeNameSnapshot ?? member.MembershipType,
            current?.MembershipType?.PlanCategory ?? string.Empty,
            current?.PriceSnapshot ?? 0m,
            current?.StartDate ?? member.StartDate,
            current?.ExpirationDate ?? member.ExpirationDate,
            current?.Status ?? (member.IsActive ? MembershipStatuses.Active : MembershipStatuses.Expired),
            amountPaid,
            current?.PaymentStatus ?? latestPayment?.Status ?? string.Empty,
            latestPayment?.PaymentType ?? string.Empty,
            current is null ? string.Empty : $"{current.MembershipTypeNameSnapshot} ({current.Status})",
            current?.CreatedAt ?? member.StartDate,
            current?.CreatedByUserId ?? string.Empty,
            member.IsActive);
    }

    public MembershipOperationResult UpdateMember(MemberEditForm form, string? userName)
    {
        var errors = ValidateMemberEdit(form);
        if (errors.Count > 0) return MembershipOperationResult.Fail(errors);

        var member = _db.Members
            .Include(item => item.CurrentMembership)
            .SingleOrDefault(item => item.Id == form.Id);
        if (member is null || member.CurrentMembership?.Status == MembershipStatuses.Cancelled) return MembershipOperationResult.Fail("The selected member was not found.");

        try
        {
            member.FirstName = Clean(form.FirstName);
            member.LastName = Clean(form.LastName);
            member.Gender = Clean(form.Gender);
            member.BirthDate = form.BirthDate?.Date ?? member.BirthDate;
            member.ContactNumber = Clean(form.ContactNumber);
            member.Address = Clean(form.Address);
            _db.SaveChanges();
            return MembershipOperationResult.Ok("Member details updated successfully.", ToMemberSummary(member));
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Failed to update member {MemberId} by {UserName}.", form.Id, UserName(userName));
            return MembershipOperationResult.Fail("The member could not be updated. Please try again.");
        }
    }

    public MembershipOperationResult DeleteMember(int id, string? userName)
    {
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var member = _db.Members
                .Include(item => item.CurrentMembership)
                .SingleOrDefault(item => item.Id == id);
            if (member is null || member.CurrentMembership?.Status == MembershipStatuses.Cancelled) return MembershipOperationResult.Fail("The selected member was not found.");

            member.IsActive = false;
            if (member.CurrentMembership is not null)
            {
                member.CurrentMembership.IsActive = false;
                member.CurrentMembership.Status = MembershipStatuses.Cancelled;
                member.CurrentMembership.UpdatedAt = DateTime.UtcNow;
                member.CurrentMembership.CancelledAt = DateTime.UtcNow;
                member.CurrentMembership.CancellationReason = $"Member deactivated by {UserName(userName)}.";
            }

            _db.SaveChanges();
            transaction.Commit();
            return MembershipOperationResult.Ok("Member deactivated successfully. Membership, payment, and attendance history were preserved.");
        }
        catch (DbUpdateException ex)
        {
            transaction.Rollback();
            _logger.LogError(ex, "Failed to deactivate member {MemberId} by {UserName}.", id, UserName(userName));
            return MembershipOperationResult.Fail("The member could not be deleted safely. Please try again.");
        }
    }
    public MembershipOperationResult EnrollMember(MemberEnrollmentForm form, string? userName)
    {
        var errors = ValidateEnrollment(form, false);
        if (errors.Count > 0) return MembershipOperationResult.Fail(errors);

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var membershipType = _db.MembershipTypes.SingleOrDefault(type => type.Id == form.MembershipTypeId);
            if (membershipType is null || !membershipType.IsActive) return MembershipOperationResult.Fail("The selected membership type is no longer available.", "MembershipTypeId");
            if (membershipType.Price <= 0) return MembershipOperationResult.Fail("The selected membership price is invalid.", "MembershipTypeId");
            if (form.AmountPaid < membershipType.Price) return MembershipOperationResult.Fail("Amount paid must be greater than or equal to the membership price.", "AmountPaid");

            var member = form.MemberId > 0 ? _db.Members.Include(item => item.CurrentMembership).SingleOrDefault(item => item.Id == form.MemberId) : null;
            member ??= new Member { MemberCode = GenerateNextMemberCode() };
            ApplyMemberFields(member, form);
            var transactionRows = CreateMembershipAndPayment(member, membershipType, form.StartDate!.Value.Date, form.AmountPaid, DefaultPaymentStatus, DefaultPaymentType, userName);

            if (member.Id == 0) _db.Members.Add(member);
            _db.SaveChanges();
            member.CurrentMembershipId = transactionRows.Membership.Id;
            member.CurrentMembership = transactionRows.Membership;
            _db.SaveChanges();
            transaction.Commit();
            return MembershipOperationResult.Ok("Member saved and membership payment recorded.", ToReceipt(member, transactionRows.Membership, transactionRows.Payment));
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return MembershipOperationResult.Fail("The selected membership type was updated. Review the current price and try again.");
        }
        catch (DbUpdateException ex)
        {
            transaction.Rollback();
            _logger.LogError(ex, "Failed to enroll member with membership type {MembershipTypeId}.", form.MembershipTypeId);
            return MembershipOperationResult.Fail($"The member and payment could not be saved: {DatabaseError(ex)}");
        }
    }

    public MembershipOperationResult RenewMember(int memberId, int membershipTypeId, DateTime startDate, decimal amountPaid, string? paymentStatus, string? paymentType, string? userName)
    {
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var member = _db.Members.Include(item => item.CurrentMembership).SingleOrDefault(item => item.Id == memberId);
            if (member is null) return MembershipOperationResult.Fail("The selected member was not found.");
            var membershipType = _db.MembershipTypes.SingleOrDefault(type => type.Id == membershipTypeId && type.IsActive);
            if (membershipType is null) return MembershipOperationResult.Fail("The selected membership type is no longer available.");
            if (membershipType.PlanCategory == MembershipPlanCategories.WalkIn) return MembershipOperationResult.Fail("Walk-In is managed separately as a fixed system option.");
            if (amountPaid < 0) return MembershipOperationResult.Fail("Amount paid must be zero or greater.");

            var transactionRows = CreateMembershipAndPayment(member, membershipType, startDate.Date, amountPaid, PaymentStatus(paymentStatus), PaymentType(paymentType), userName);
            _db.SaveChanges();
            member.CurrentMembershipId = transactionRows.Membership.Id;
            member.CurrentMembership = transactionRows.Membership;
            _db.SaveChanges();
            transaction.Commit();
            return MembershipOperationResult.Ok("Membership renewed and payment recorded.", ToMemberSummary(member));
        }
        catch (DbUpdateException ex)
        {
            transaction.Rollback();
            _logger.LogError(ex, "Failed to renew member {MemberId} with membership type {MembershipTypeId}.", memberId, membershipTypeId);
            return MembershipOperationResult.Fail($"The renewal could not be saved: {DatabaseError(ex)}");
        }
    }

    public DateTime CalculateExpiration(DateTime startDate, int durationValue, string durationUnit) => durationUnit switch
    {
        MembershipDurationUnits.Day => startDate.AddDays(durationValue),
        MembershipDurationUnits.Week => startDate.AddDays(durationValue * 7),
        MembershipDurationUnits.Month => startDate.AddMonths(durationValue),
        MembershipDurationUnits.Year => startDate.AddYears(durationValue),
        _ => startDate
    };

    private (MemberMembership Membership, Payment Payment) CreateMembershipAndPayment(Member member, MembershipType membershipType, DateTime startDate, decimal amountPaid, string? paymentStatus, string? paymentType, string? userName)
    {
        if (member.CurrentMembership is not null)
        {
            member.CurrentMembership.IsActive = false;
            member.CurrentMembership.UpdatedAt = DateTime.UtcNow;
        }

        var expiration = CalculateExpiration(startDate, membershipType.DurationValue, membershipType.DurationUnit);
        var price = decimal.Round(membershipType.Price, 2);
        var finalAmountPaid = decimal.Round(amountPaid, 2);
        var finalPaymentStatus = PaymentStatus(paymentStatus);
        var status = ResolveStatus(membershipType, startDate, expiration, finalAmountPaid, finalPaymentStatus);
        var membership = new MemberMembership
        {
            Member = member,
            MembershipTypeId = membershipType.Id,
            MembershipType = membershipType,
            MembershipTypeNameSnapshot = membershipType.Name,
            PriceSnapshot = price,
            StartDate = startDate,
            ExpirationDate = expiration,
            Status = status,
            AmountPaid = finalAmountPaid,
            PaymentStatus = finalPaymentStatus,
            CreatedAt = DateTime.UtcNow,
            CreatedByUserId = UserName(userName),
            IsActive = true,
            CancellationReason = string.Empty
        };
        var payment = new Payment
        {
            Member = member,
            MembershipTypeId = membershipType.Id,
            MembershipType = membershipType,
            MemberMembership = membership,
            MembershipTypeNameSnapshot = membershipType.Name,
            PriceSnapshot = price,
            Amount = finalAmountPaid,
            PaymentDate = DateTime.Now,
            PaymentType = PaymentType(paymentType),
            Status = finalPaymentStatus,
            ProcessedByUserId = UserName(userName)
        };
        member.MembershipTypeId = membershipType.Id;
        member.CurrentMembershipType = membershipType;
        member.CurrentMembershipId = null;
        member.CurrentMembership = null;
        member.MembershipType = membershipType.Name;
        member.StartDate = startDate;
        member.ExpirationDate = expiration;
        member.IsActive = status is MembershipStatuses.Active or MembershipStatuses.NearExpiry;
        _db.MemberMemberships.Add(membership);
        _db.Payments.Add(payment);
        return (membership, payment);
    }

    private string ResolveStatus(MembershipType type, DateTime startDate, DateTime expiration, decimal amountPaid, string? paymentStatus)
    {
        if (!PaymentStatus(paymentStatus).Equals("Paid", StringComparison.OrdinalIgnoreCase) && amountPaid < type.Price) return MembershipStatuses.PendingPayment;
        var today = DateTime.Today;
        if (type.PlanCategory == MembershipPlanCategories.WalkIn) return expiration.Date <= today ? MembershipStatuses.WalkInCompleted : MembershipStatuses.Active;
        if (expiration.Date < today) return MembershipStatuses.Expired;
        return expiration.Date <= today.AddDays(NearExpiryDays) ? MembershipStatuses.NearExpiry : MembershipStatuses.Active;
    }

    private void UpdateComputedStatuses()
    {
        var memberships = _db.MemberMemberships.Include(item => item.MembershipType).Where(item => item.IsActive).ToList();
        var changed = false;
        foreach (var membership in memberships)
        {
            if (membership.MembershipType is null || membership.Status == MembershipStatuses.Cancelled) continue;
            var status = ResolveStatus(membership.MembershipType, membership.StartDate, membership.ExpirationDate, membership.AmountPaid, membership.PaymentStatus);
            if (membership.Status == status) continue;
            membership.Status = status;
            membership.UpdatedAt = DateTime.UtcNow;
            changed = true;
        }

        if (changed) _db.SaveChanges();
    }

    private Dictionary<string, string[]> ValidateMembershipType(MembershipTypeForm form)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(form.Name)) errors["Name"] = ["Name is required."];
        else if (form.Name.Trim().Length > 100) errors["Name"] = ["Name cannot exceed 100 characters."];
        if (!MembershipPlanCategories.All.Contains(form.PlanCategory)) errors["PlanCategory"] = ["Plan category is invalid."];
        if (!MembershipDurationUnits.All.Contains(form.DurationUnit)) errors["DurationUnit"] = ["Duration unit is invalid."];
        if (!string.Equals(form.PlanCategory, MembershipPlanCategories.Subscription, StringComparison.OrdinalIgnoreCase)) errors["PlanCategory"] = ["Only subscription membership types can be created here."];
        if (form.Price <= 0) errors["Price"] = ["Price must be greater than zero."];
        if (form.DurationValue <= 0) errors["DurationValue"] = ["Duration must be greater than zero."];
        return errors;
    }

    private Dictionary<string, string[]> ValidateEnrollment(MemberEnrollmentForm form, bool isRenewal)
    {
        var errors = new Dictionary<string, string[]>();
        if (!isRenewal && string.IsNullOrWhiteSpace(form.FirstName)) errors["FirstName"] = ["First name is required."];
        if (!isRenewal && string.IsNullOrWhiteSpace(form.LastName)) errors["LastName"] = ["Last name is required."];
        if (form.MembershipTypeId <= 0) errors["MembershipTypeId"] = ["Membership Type is required."];
        if (form.StartDate is null) errors["StartDate"] = ["Start Date is required."];
        if (form.AmountPaid <= 0) errors["AmountPaid"] = ["Amount paid must be greater than zero."];
        return errors;
    }

    private Dictionary<string, string[]> ValidateMemberEdit(MemberEditForm form)
    {
        var errors = new Dictionary<string, string[]>();
        if (form.Id <= 0) errors["Id"] = ["Member is required."];
        if (string.IsNullOrWhiteSpace(form.FirstName)) errors["FirstName"] = ["First name is required."];
        else if (form.FirstName.Trim().Length > 100) errors["FirstName"] = ["First name cannot exceed 100 characters."];
        if (string.IsNullOrWhiteSpace(form.LastName)) errors["LastName"] = ["Last name is required."];
        else if (form.LastName.Trim().Length > 100) errors["LastName"] = ["Last name cannot exceed 100 characters."];
        if (Clean(form.Gender).Length > 30) errors["Gender"] = ["Gender cannot exceed 30 characters."];
        if (Clean(form.ContactNumber).Length > 30) errors["ContactNumber"] = ["Contact number cannot exceed 30 characters."];
        if (Clean(form.Address).Length > 250) errors["Address"] = ["Address cannot exceed 250 characters."];
        return errors;
    }
    private void ApplyMemberFields(Member member, MemberEnrollmentForm form)
    {
        member.FirstName = Clean(form.FirstName);
        member.LastName = Clean(form.LastName);
        member.Gender = Clean(form.Gender);
        member.BirthDate = form.BirthDate?.Date ?? DateTime.Today;
        member.ContactNumber = Clean(form.ContactNumber);
        member.Address = Clean(form.Address);
    }

    private string GenerateNextMemberCode()
    {
        var next = _db.Members.AsNoTracking().Select(item => item.MemberCode).AsEnumerable().Select(MemberNumber).DefaultIfEmpty(0).Max() + 1;
        var candidate = $"MBR-{next:D4}";
        while (_db.Members.Any(item => item.MemberCode == candidate)) candidate = $"MBR-{++next:D4}";
        return candidate;
    }

    private static int MemberNumber(string value) => value.StartsWith("MBR-", StringComparison.OrdinalIgnoreCase) && int.TryParse(value[4..], out var number) ? number : 0;

    private int[] BuildWeeklyAttendance()
    {
        var today = DateTime.Today;
        var days = Enumerable.Range(0, 7).Select(offset => today.AddDays(offset - 6)).ToArray();
        if (!_db.Attendance.Any()) return new int[7];
        return days.Select(day => _db.Attendance.Count(attendance => attendance.Date.Date == day.Date)).ToArray();
    }

    private bool NameExists(string name, int? excludingId = null)
    {
        var normalized = name.Trim().ToUpperInvariant();
        return _db.MembershipTypes.Any(item => item.Name.Trim().ToUpper() == normalized && (excludingId == null || item.Id != excludingId));
    }

    private MembershipTypeSummary ToSummary(MembershipType item) => new(
        item.Id,
        item.Name,
        item.Description ?? string.Empty,
        item.PlanCategory,
        item.Price,
        item.DurationValue,
        item.DurationUnit,
        item.IsSubscription,
        item.IsActive,
        _db.MemberMemberships.Count(membership => membership.MembershipTypeId == item.Id && membership.IsActive && membership.Status != MembershipStatuses.Cancelled),
        item.PlanCategory != MembershipPlanCategories.WalkIn && !_db.MemberMemberships.Any(membership => membership.MembershipTypeId == item.Id) && !_db.Members.Any(member => member.MembershipTypeId == item.Id) && !_db.Payments.Any(payment => payment.MembershipTypeId == item.Id),
        item.RowVersion ?? Array.Empty<byte>());

    private static MembershipReceiptSummary ToReceipt(Member member, MemberMembership membership, Payment payment)
    {
        var membershipPrice = decimal.Round(membership.PriceSnapshot, 2);
        var amountPaid = decimal.Round(payment.Amount, 2);
        return new MembershipReceiptSummary(
            GymName,
            $"RCP-{payment.Id:D6}",
            payment.PaymentDate,
            member.MemberCode,
            $"{member.FirstName} {member.LastName}".Trim(),
            membership.MembershipTypeNameSnapshot,
            membership.StartDate,
            membership.ExpirationDate,
            membershipPrice,
            amountPaid,
            decimal.Round(amountPaid - membershipPrice, 2),
            DefaultPaymentStatus,
            DefaultPaymentType,
            payment.ProcessedByUserId,
            "Thank you for choosing RJHMR Gym!");
    }

    private static MembershipMemberSummary ToMemberSummary(Member member, IReadOnlyDictionary<long, decimal>? paidByMembership = null)
    {
        var current = member.CurrentMembership;
        var amountPaid = current is null
            ? 0m
            : paidByMembership is null
                ? current.AmountPaid
                : paidByMembership.TryGetValue(current.Id, out var totalPaid) ? totalPaid : 0m;

        return new MembershipMemberSummary(
            member.Id,
            member.MemberCode,
            $"{member.FirstName} {member.LastName}".Trim(),
            current?.MembershipTypeNameSnapshot ?? member.MembershipType,
            current?.MembershipType?.PlanCategory ?? string.Empty,
            current?.StartDate ?? member.StartDate,
            current?.ExpirationDate ?? member.ExpirationDate,
            current?.Status ?? (member.IsActive ? MembershipStatuses.Active : MembershipStatuses.Expired),
            current?.PriceSnapshot ?? 0m,
            amountPaid,
            current?.PaymentStatus ?? string.Empty);
    }

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;

    private static string PaymentStatus(string? value) => string.IsNullOrWhiteSpace(value) ? "Paid" : value.Trim();

    private static string PaymentType(string? value) => string.IsNullOrWhiteSpace(value) ? "Cash" : value.Trim();
    private static string? NormalizeOptional(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    private static string DatabaseError(Exception exception) => exception.GetBaseException().Message;

    private static string UserName(string? userName) => string.IsNullOrWhiteSpace(userName) ? "System" : userName.Trim();
}













