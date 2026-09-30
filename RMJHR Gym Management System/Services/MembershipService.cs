using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed class MembershipService : IMembershipService
{
    private const string GymName = "RMJHR GYM MANAGEMENT";
    private const string DefaultPaymentStatus = "Paid";
    private const string DefaultPaymentType = "Cash";
    private const string GCashPaymentType = "GCash";
    private const int GCashReferenceMaxLength = 80;
    private const int NearExpiryDays = 7;
    private readonly ApplicationDbContext _db;
    private readonly ILogger<MembershipService> _logger;
    private readonly IAppDateTimeProvider _clock;

    public MembershipService(ApplicationDbContext db, ILogger<MembershipService> logger, IAppDateTimeProvider clock)
    {
        _db = db;
        _logger = logger;
        _clock = clock;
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

        var membershipTypes = query.ToList();
        var membershipTypeIds = membershipTypes.Select(item => item.Id).ToArray();
        var registeredActiveCounts = _db.MemberMemberships
            .AsNoTracking()
            .Where(membership =>
                membershipTypeIds.Contains(membership.MembershipTypeId) &&
                membership.IsActive &&
                _db.Members.Any(member => member.Id == membership.MemberId && !member.IsArchived) &&
                (membership.Status == MembershipStatuses.Active || membership.Status == MembershipStatuses.NearExpiry))
            .GroupBy(membership => membership.MembershipTypeId)
            .Select(group => new { MembershipTypeId = group.Key, ActiveMembers = group.Count() })
            .ToDictionary(item => item.MembershipTypeId, item => item.ActiveMembers);
        var currentWalkInCounts = GetCurrentWalkInActiveCounts(membershipTypeIds);
        var membershipTypesWithMemberMemberships = _db.MemberMemberships
            .AsNoTracking()
            .Where(membership => membershipTypeIds.Contains(membership.MembershipTypeId))
            .Select(membership => membership.MembershipTypeId)
            .Distinct()
            .ToHashSet();
        var membershipTypesWithMembers = _db.Members
            .AsNoTracking()
            .Where(member => member.MembershipTypeId.HasValue && membershipTypeIds.Contains(member.MembershipTypeId.Value))
            .Select(member => member.MembershipTypeId!.Value)
            .Distinct()
            .ToHashSet();
        var membershipTypesWithPayments = _db.Payments
            .AsNoTracking()
            .Where(payment => payment.MembershipTypeId.HasValue && membershipTypeIds.Contains(payment.MembershipTypeId.Value))
            .Select(payment => payment.MembershipTypeId!.Value)
            .Distinct()
            .ToHashSet();

        return membershipTypes.Select(item => new MembershipTypeSummary(
                item.Id,
                item.Name,
                item.Description ?? string.Empty,
                item.PlanCategory,
                item.Price,
                item.DurationValue,
                item.DurationUnit,
                item.IsSubscription,
                item.IsActive,
                item.PlanCategory == MembershipPlanCategories.WalkIn
                    ? currentWalkInCounts.GetValueOrDefault(item.Id)
                    : registeredActiveCounts.GetValueOrDefault(item.Id),
                !membershipTypesWithMemberMemberships.Contains(item.Id) &&
                    !membershipTypesWithMembers.Contains(item.Id) &&
                    !membershipTypesWithPayments.Contains(item.Id),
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
            CreatedAt = _clock.Now,
            UpdatedAt = _clock.Now,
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
        item.UpdatedAt = _clock.Now;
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
        item.UpdatedAt = _clock.Now;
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
        item.UpdatedAt = _clock.Now;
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

    public MembershipManagementData GetMembershipManagementData(string? memberSearch = null, int? membershipTypeId = null, string? statusFilter = null)
    {
        UpdateComputedStatuses();

        var query = _db.Members
            .AsNoTracking()
            .Include(member => member.CurrentMembership)
                .ThenInclude(membership => membership!.MembershipType)
            .Where(member => member.CurrentMembership == null || member.CurrentMembership.Status != MembershipStatuses.Cancelled)
            .AsQueryable();

        if (string.Equals(statusFilter, "Archived", StringComparison.OrdinalIgnoreCase))
            query = query.Where(member => member.IsArchived);
        else if (!string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
            query = query.Where(member => !member.IsArchived);

        var normalizedSearch = memberSearch?.Trim();
        if (!string.IsNullOrWhiteSpace(normalizedSearch))
        {
            var search = normalizedSearch.ToUpper();
            query = query.Where(member =>
                member.MemberCode.ToUpper().Contains(search) ||
                member.FirstName.ToUpper().Contains(search) ||
                member.LastName.ToUpper().Contains(search) ||
                (member.FirstName + " " + member.LastName).ToUpper().Contains(search) ||
                member.MembershipType.ToUpper().Contains(search) ||
                (member.CurrentMembership != null &&
                    (member.CurrentMembership.MembershipTypeNameSnapshot.ToUpper().Contains(search) ||
                    (member.CurrentMembership.MembershipType != null && member.CurrentMembership.MembershipType.Name.ToUpper().Contains(search)))));
        }

        if (membershipTypeId is > 0) query = query.Where(member => member.MembershipTypeId == membershipTypeId);
        if (!string.IsNullOrWhiteSpace(statusFilter) &&
            !string.Equals(statusFilter, "Archived", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
        {
            query = statusFilter switch
            {
                MembershipPlanCategories.WalkIn => query.Where(member => member.CurrentMembership != null && member.CurrentMembership.MembershipType != null && member.CurrentMembership.MembershipType.PlanCategory == MembershipPlanCategories.WalkIn),
                MembershipPlanCategories.Subscription => query.Where(member => member.CurrentMembership != null && member.CurrentMembership.MembershipType != null && member.CurrentMembership.MembershipType.PlanCategory == MembershipPlanCategories.Subscription),
                MembershipStatuses.Expired => query.Where(member => member.CurrentMembership != null && (member.CurrentMembership.Status == MembershipStatuses.Expired || member.CurrentMembership.Status == MembershipStatuses.Inactive)),
                MembershipStatuses.Inactive => query.Where(member => member.CurrentMembership != null && (member.CurrentMembership.Status == MembershipStatuses.Expired || member.CurrentMembership.Status == MembershipStatuses.Inactive)),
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
        var expiredMembers = members.Count(member => member.Status == MembershipStatuses.Expired || member.Status == MembershipStatuses.Inactive || member.Status == MembershipStatuses.WalkInCompleted);
        var walkInMembers = members.Count(member => member.PlanCategory == MembershipPlanCategories.WalkIn);
        var subscriptionMembers = members.Count(member => member.PlanCategory == MembershipPlanCategories.Subscription);

        var today = _clock.Today;
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var payments = _db.Payments.AsNoTracking().Include(payment => payment.Member).ToList();

        return new MembershipManagementData(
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
                payment.Member is null ? (payment.CustomerName ?? "Walk-In Customer") : $"{payment.Member.FirstName} {payment.Member.LastName}".Trim(),
                payment.PaymentDate.ToString("MMM d, yyyy"),
                payment.PaymentType,
                payment.Amount,
                payment.Status)).ToList(),
            BuildWeeklyAttendance());
    }

    public MemberDetailsSummary? GetMemberDetails(int id)
    {
        UpdateComputedStatuses();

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
        var membershipHistory = _db.MemberMemberships
            .AsNoTracking()
            .Where(membership => membership.MemberId == member.Id && membership.Status != MembershipStatuses.Cancelled)
            .OrderByDescending(membership => membership.StartDate)
            .ThenByDescending(membership => membership.Id)
            .Select(membership => new MembershipHistorySummary(
                membership.MembershipTypeNameSnapshot,
                membership.StartDate,
                membership.ExpirationDate,
                membership.Status,
                membership.AmountPaid,
                membership.PaymentStatus))
            .ToList();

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
            DisplayStaffName(current?.CreatedByUserId),
            member.IsActive,
            membershipHistory);
    }

    public MembershipOperationResult UpdateMember(MemberEditForm form, string? userName)
    {
        var errors = ValidateMemberEdit(form);
        if (errors.Count > 0) return MembershipOperationResult.Fail(errors);

        var member = _db.Members
            .Include(item => item.CurrentMembership)
            .SingleOrDefault(item => item.Id == form.Id);
        if (member is null || member.IsArchived || member.CurrentMembership?.Status == MembershipStatuses.Cancelled) return MembershipOperationResult.Fail("The selected member was not found.");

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

    public MembershipOperationResult ArchiveMember(int id, int? archivedByUserId)
    {
        try
        {
            using var transaction = _db.Database.BeginTransaction();
            var member = _db.Members.SingleOrDefault(item => item.Id == id);
            if (member is null) return MembershipOperationResult.Fail("The selected member was not found.");
            if (member.IsArchived) return MembershipOperationResult.Ok("Member is already archived.");

            member.IsArchived = true;
            member.ArchivedAt = _clock.Now;
            member.ArchivedByUserId = archivedByUserId;
            member.RestoredAt = null;
            member.RestoredByUserId = null;
            _db.SaveChanges();
            transaction.Commit();
            return MembershipOperationResult.Ok("Member archived successfully.");
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Failed to archive member {MemberId} by user {UserId}.", id, archivedByUserId);
            return MembershipOperationResult.Fail("The member could not be archived. Please try again.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected failure archiving member {MemberId} by user {UserId}.", id, archivedByUserId);
            return MembershipOperationResult.Fail("The member could not be archived. Please try again.");
        }
    }

    public MembershipOperationResult RestoreMember(int id, int? restoredByUserId)
    {
        try
        {
            using var transaction = _db.Database.BeginTransaction();
            var member = _db.Members.SingleOrDefault(item => item.Id == id);
            if (member is null) return MembershipOperationResult.Fail("The selected member was not found.");
            if (!member.IsArchived) return MembershipOperationResult.Ok("Member is already active.");

            member.IsArchived = false;
            member.RestoredAt = _clock.Now;
            member.RestoredByUserId = restoredByUserId;
            _db.SaveChanges();
            transaction.Commit();
            return MembershipOperationResult.Ok("Member restored successfully.");
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Failed to restore member {MemberId} by user {UserId}.", id, restoredByUserId);
            return MembershipOperationResult.Fail("The member could not be restored. Please try again.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected failure restoring member {MemberId} by user {UserId}.", id, restoredByUserId);
            return MembershipOperationResult.Fail("The member could not be restored. Please try again.");
        }
    }
    public MembershipOperationResult EnrollMember(MemberEnrollmentForm form, string? userName)
    {
        var errors = ValidateEnrollment(form, false);
        if (errors.Count > 0) return MembershipOperationResult.Fail(errors);
        if (form.MemberId > 0) return MembershipOperationResult.Fail("Existing members must be renewed from Payments. Do not register the same member again.", "MemberId");

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            AcquireMemberCodeGenerationLock();
            var membershipType = _db.MembershipTypes.SingleOrDefault(type => type.Id == form.MembershipTypeId);
            if (membershipType is null || !membershipType.IsActive) return MembershipOperationResult.Fail("The selected membership type is no longer available.", "MembershipTypeId");
            if (membershipType.PlanCategory != MembershipPlanCategories.Subscription || !membershipType.IsSubscription)
                return MembershipOperationResult.Fail("Walk-In cannot be selected during member registration. Use Payments for Walk-In transactions.", "MembershipTypeId");
            if (membershipType.Price <= 0) return MembershipOperationResult.Fail("The selected membership price is invalid.", "MembershipTypeId");
            var paymentMethod = PaymentType(form.PaymentType);
            var paymentValidation = ValidatePaymentMethod(paymentMethod, form.GCashReferenceNumber, "GCashReferenceNumber");
            if (paymentValidation.Count > 0) return MembershipOperationResult.Fail(paymentValidation);
            if (IsGCashPayment(paymentMethod) && GCashReferenceAlreadyUsed(form.GCashReferenceNumber)) return MembershipOperationResult.Fail("This GCash reference number has already been used.", "GCashReferenceNumber");
            var paymentAmounts = CalculatePaymentAmounts(membershipType.Price, form.AmountPaid, paymentMethod);
            if (!paymentAmounts.IsSufficient) return MembershipOperationResult.Fail("Cash received is insufficient for this payment.", "AmountPaid");
            if (PotentialDuplicateMemberExists(form))
                return MembershipOperationResult.Fail("A matching member already exists. Search and renew the existing member from Payments instead of registering a duplicate.", "FirstName");

            var member = new Member { MemberCode = GenerateNextMemberCode() };
            ApplyMemberFields(member, form);
            var transactionRows = CreateMembershipAndPayment(member, membershipType, form.StartDate!.Value.Date, paymentAmounts.AmountPaid, paymentAmounts.CashReceived, paymentAmounts.ChangeAmount, DefaultPaymentStatus, paymentMethod, form.GCashReferenceNumber, userName);

            if (member.Id == 0) _db.Members.Add(member);
            _db.SaveChanges();
            member.CurrentMembershipId = transactionRows.Membership.Id;
            member.CurrentMembership = transactionRows.Membership;
            _db.SaveChanges();
            transaction.Commit();
            return MembershipOperationResult.Ok("Payment confirmed. Member saved and sales receipt generated.", ToReceipt(member, transactionRows.Membership, transactionRows.Payment));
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
            return MembershipOperationResult.Fail(PaymentProcessingError(ex, "Member registration could not be completed. Please try again."));
        }
    }

    public MembershipOperationResult ProcessWalkInPayment(WalkInPaymentForm form, string? userName)
    {
        var errors = ValidateWalkInPayment(form);
        if (errors.Count > 0) return MembershipOperationResult.Fail(errors);

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            AcquireMemberCodeGenerationLock();
            var walkInType = _db.MembershipTypes.SingleOrDefault(type => type.Id == form.MembershipTypeId && type.IsActive);
            if (walkInType is null || !string.Equals(walkInType.PlanCategory, MembershipPlanCategories.WalkIn, StringComparison.OrdinalIgnoreCase))
                return MembershipOperationResult.Fail("The selected Walk-In plan is unavailable.", "MembershipTypeId");
            if (walkInType.Price <= 0) return MembershipOperationResult.Fail("The selected membership price is invalid.", "MembershipTypeId");
            var paymentMethod = PaymentType(form.PaymentType);
            var paymentValidation = ValidatePaymentMethod(paymentMethod, form.GCashReferenceNumber, "GCashReferenceNumber");
            if (paymentValidation.Count > 0) return MembershipOperationResult.Fail(paymentValidation);
            if (IsGCashPayment(paymentMethod) && GCashReferenceAlreadyUsed(form.GCashReferenceNumber)) return MembershipOperationResult.Fail("This GCash reference number has already been used.", "GCashReferenceNumber");
            var paymentAmounts = CalculatePaymentAmounts(walkInType.Price, form.AmountPaid, paymentMethod);
            if (!paymentAmounts.IsSufficient) return MembershipOperationResult.Fail("Cash received is insufficient for this payment.", "AmountPaid");

            var paymentDate = (form.WalkInDate?.Date ?? _clock.Today).Add(_clock.Now.TimeOfDay);
            var payment = new Payment
            {
                MemberId = null,
                CustomerName = Clean(form.CustomerName),
                ContactNumber = Clean(form.ContactNumber),
                Amount = paymentAmounts.AmountPaid,
                CashReceived = paymentAmounts.CashReceived,
                ChangeAmount = paymentAmounts.ChangeAmount,
                PaymentType = paymentMethod,
                GCashReferenceNumber = IsGCashPayment(paymentMethod) ? NormalizeOptional(form.GCashReferenceNumber) : null,
                MembershipTypeId = walkInType.Id,
                MembershipType = walkInType,
                MemberMembershipId = null,
                MembershipTypeNameSnapshot = walkInType.Name,
                PriceSnapshot = decimal.Round(walkInType.Price, 2),
                PaymentDate = paymentDate,
                Status = DefaultPaymentStatus,
                ProcessedByUserId = UserName(userName)
            };

            _db.Payments.Add(payment);
            _db.WalkInTransactions.Add(new WalkInTransaction
            {
                Payment = payment,
                MembershipTypeId = walkInType.Id,
                MembershipType = walkInType,
                CustomerName = payment.CustomerName ?? string.Empty,
                ContactNumber = payment.ContactNumber,
                WalkInDate = paymentDate.Date,
                WalkInPlanNameSnapshot = walkInType.Name,
                PriceSnapshot = decimal.Round(walkInType.Price, 2),
                AmountPaid = paymentAmounts.AmountPaid,
                CreatedAt = _clock.Now,
                ProcessedByUserId = UserName(userName)
            });
            _db.SaveChanges();
            transaction.Commit();
            return MembershipOperationResult.Ok("Walk-In payment confirmed and receipt generated.", ToReceipt(null, null, payment));
        }
        catch (DbUpdateException ex)
        {
            transaction.Rollback();
            _logger.LogError(ex, "Failed to record walk-in payment for {CustomerName}.", Clean(form.CustomerName));
            return MembershipOperationResult.Fail(PaymentProcessingError(ex, "The Walk-In payment could not be completed. Please try again."));
        }
    }

    public MembershipOperationResult RenewMember(int memberId, int membershipTypeId, decimal amountPaid, string? paymentType, string? gCashReferenceNumber, string? userName)
    {
        var errors = ValidateRenewal(memberId, membershipTypeId, amountPaid, paymentType, gCashReferenceNumber);
        if (errors.Count > 0) return MembershipOperationResult.Fail(errors);
        var method = PaymentType(paymentType);

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            AcquireRenewalLock(memberId);
            UpdateComputedStatuses();
            var member = _db.Members
                .Include(item => item.CurrentMembership)
                    .ThenInclude(membership => membership!.MembershipType)
                .SingleOrDefault(item => item.Id == memberId);
            if (member is null || member.IsArchived) return MembershipOperationResult.Fail("The selected member was not found.");
            var renewalBaseMembership = member.CurrentMembership ?? _db.MemberMemberships
                .Include(membership => membership.MembershipType)
                .Where(membership => membership.MemberId == member.Id && membership.Status != MembershipStatuses.Cancelled)
                .OrderByDescending(membership => membership.ExpirationDate)
                .ThenByDescending(membership => membership.Id)
                .FirstOrDefault();
            if (renewalBaseMembership is null) return MembershipOperationResult.Fail("This member has no membership history to renew.");
            if (renewalBaseMembership.MembershipType?.PlanCategory == MembershipPlanCategories.WalkIn)
                return MembershipOperationResult.Fail("Walk-In access cannot be renewed. Create a new one-day Walk-In transaction instead.");
            if (renewalBaseMembership.MembershipType?.PlanCategory != MembershipPlanCategories.Subscription)
                return MembershipOperationResult.Fail("Only subscription memberships can be renewed.");
            var membershipType = _db.MembershipTypes.SingleOrDefault(type => type.Id == membershipTypeId && type.IsActive);
            if (membershipType is null) return MembershipOperationResult.Fail("The selected membership type is unavailable.");
            if (membershipType.PlanCategory != MembershipPlanCategories.Subscription)
                return MembershipOperationResult.Fail("The selected membership type is not available for renewal.");
            if (membershipType.Price <= 0) return MembershipOperationResult.Fail("The selected membership price is invalid.");
            if (membershipType.DurationValue <= 0 || !MembershipDurationUnits.All.Contains(membershipType.DurationUnit)) return MembershipOperationResult.Fail("The selected membership duration is invalid.");
            if (membershipType.PlanCategory == MembershipPlanCategories.WalkIn) return MembershipOperationResult.Fail("Walk-In is managed separately as a fixed system option.");
            if (IsGCashPayment(method) && GCashReferenceAlreadyUsed(gCashReferenceNumber)) return MembershipOperationResult.Fail("This GCash reference number has already been used.", "gCashReferenceNumber");
            var paymentAmounts = CalculatePaymentAmounts(membershipType.Price, amountPaid, method);
            if (!paymentAmounts.IsSufficient) return MembershipOperationResult.Fail("Cash received is insufficient for this payment.", "amountPaid");

            var previousMembershipType = renewalBaseMembership.MembershipTypeNameSnapshot;
            var renewalStartDate = CalculateRenewalStartDate(member.Id);
            var renewalExpirationDate = CalculateExpiration(renewalStartDate, membershipType.DurationValue, membershipType.DurationUnit);
            if (MembershipPeriodOverlaps(member.Id, renewalStartDate, renewalExpirationDate))
                return MembershipOperationResult.Fail("The renewal period overlaps an existing membership period.");

            var replaceCurrentMembership = member.CurrentMembership is null || member.CurrentMembership.ExpirationDate.Date < _clock.Today;
            var transactionRows = CreateMembershipAndPayment(member, membershipType, renewalStartDate, paymentAmounts.AmountPaid, paymentAmounts.CashReceived, paymentAmounts.ChangeAmount, DefaultPaymentStatus, method, gCashReferenceNumber, userName, replaceCurrentMembership);
            _db.SaveChanges();
            if (replaceCurrentMembership)
            {
                member.CurrentMembershipId = transactionRows.Membership.Id;
                member.CurrentMembership = transactionRows.Membership;
                _db.SaveChanges();
            }
            transaction.Commit();
            return MembershipOperationResult.Ok("Membership renewed and payment recorded.", ToReceipt(member, transactionRows.Membership, transactionRows.Payment, previousMembershipType));
        }
        catch (DbUpdateException ex)
        {
            transaction.Rollback();
            _logger.LogError(ex, "Failed to renew member {MemberId} with membership type {MembershipTypeId}.", memberId, membershipTypeId);
            return MembershipOperationResult.Fail(PaymentProcessingError(ex, "The renewal could not be completed. Please try again."));
        }
    }

    public DateTime CalculateExpiration(DateTime startDate, int durationValue, string durationUnit) => durationUnit switch
    {
        MembershipDurationUnits.Day => startDate.AddDays(durationValue).AddDays(-1),
        MembershipDurationUnits.Week => startDate.AddDays(durationValue * 7).AddDays(-1),
        MembershipDurationUnits.Month => startDate.AddMonths(durationValue).AddDays(-1),
        MembershipDurationUnits.Year => startDate.AddYears(durationValue).AddDays(-1),
        _ => startDate
    };

    public DateTime CalculateRenewalStartDate(int memberId)
    {
        var today = _clock.Today;
        var latestExpiration = _db.MemberMemberships
            .AsNoTracking()
            .Where(membership => membership.MemberId == memberId && membership.Status != MembershipStatuses.Cancelled)
            .Select(membership => (DateTime?)membership.ExpirationDate)
            .Max();

        return latestExpiration.HasValue && latestExpiration.Value.Date >= today
            ? latestExpiration.Value.Date.AddDays(1)
            : today;
    }

    public SalesReportResult GetSalesReport(SalesReportFilter filter)
    {
        var query = _db.Payments
            .AsNoTracking()
            .Include(payment => payment.Member)
            .Include(payment => payment.MembershipType)
            .AsQueryable();

        if (filter.DateFrom.HasValue)
        {
            var start = filter.DateFrom.Value.Date;
            query = query.Where(payment => payment.PaymentDate >= start);
        }
        if (filter.DateTo.HasValue)
        {
            var exclusiveEnd = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(payment => payment.PaymentDate < exclusiveEnd);
        }
        if (filter.MembershipTypeId is > 0) query = query.Where(payment => payment.MembershipTypeId == filter.MembershipTypeId);
        if (!string.IsNullOrWhiteSpace(filter.PaymentMethod)) query = query.Where(payment => payment.PaymentType == filter.PaymentMethod);
        if (!string.IsNullOrWhiteSpace(filter.Status)) query = query.Where(payment => payment.Status == filter.Status);
        else query = query.Where(payment => payment.Status == DefaultPaymentStatus);

        var rows = query
            .OrderByDescending(payment => payment.PaymentDate)
            .ToList()
            .Select(ToSalesReportRow)
            .ToList();
        if (!string.IsNullOrWhiteSpace(filter.PaymentType)) rows = rows.Where(row => row.PaymentType == filter.PaymentType).ToList();
        var search = filter.SearchTerm?.Trim();
        if (!string.IsNullOrWhiteSpace(search))
        {
            rows = rows
                .Where(row =>
                    row.ReceiptNumber.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    row.CustomerName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    row.MemberCode.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    row.MembershipPlan.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    row.GCashReferenceNumber.Contains(search, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return new SalesReportResult(
            rows,
            rows.Sum(row => row.Amount),
            rows.Count,
            rows.Where(row => row.PaymentType == "Registration").Sum(row => row.Amount),
            rows.Where(row => row.PaymentType == "Renewal").Sum(row => row.Amount),
            rows.Where(row => row.PaymentType == "Walk-In").Sum(row => row.Amount));
    }

    public MembershipReceiptSummary? GetReceipt(int paymentId)
    {
        var payment = _db.Payments
            .AsNoTracking()
            .Include(item => item.Member)
            .Include(item => item.MembershipType)
            .Include(item => item.MemberMembership)
            .SingleOrDefault(item => item.Id == paymentId);
        if (payment is null) return null;

        var previousMembershipType = payment.MemberId is null ? string.Empty : _db.MemberMemberships
            .AsNoTracking()
            .Where(membership => membership.MemberId == payment.MemberId && membership.Id != payment.MemberMembershipId && membership.CreatedAt <= (payment.MemberMembership == null ? payment.PaymentDate : payment.MemberMembership.CreatedAt))
            .OrderByDescending(membership => membership.CreatedAt)
            .Select(membership => membership.MembershipTypeNameSnapshot)
            .FirstOrDefault() ?? string.Empty;

        return ToReceipt(payment.Member, payment.MemberMembership, payment, previousMembershipType);
    }

    private (MemberMembership Membership, Payment Payment) CreateMembershipAndPayment(Member member, MembershipType membershipType, DateTime startDate, decimal amountPaid, decimal cashReceived, decimal changeAmount, string? paymentStatus, string? paymentType, string? gCashReferenceNumber, string? userName, bool replaceCurrentMembership = true)
    {
        if (replaceCurrentMembership && member.CurrentMembership is not null)
        {
            member.CurrentMembership.IsActive = false;
            member.CurrentMembership.UpdatedAt = _clock.Now;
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
            CreatedAt = _clock.Now,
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
            Amount = price,
            CashReceived = decimal.Round(cashReceived, 2),
            ChangeAmount = decimal.Round(changeAmount, 2),
            PaymentDate = _clock.Now,
            PaymentType = PaymentType(paymentType),
            GCashReferenceNumber = IsGCashPayment(paymentType) ? NormalizeOptional(gCashReferenceNumber) : null,
            Status = finalPaymentStatus,
            ProcessedByUserId = UserName(userName)
        };
        if (replaceCurrentMembership)
        {
            member.MembershipTypeId = membershipType.Id;
            member.CurrentMembershipType = membershipType;
            member.CurrentMembershipId = null;
            member.CurrentMembership = null;
            member.MembershipType = membershipType.Name;
            member.StartDate = startDate;
            member.ExpirationDate = expiration;
            member.IsActive = IsCurrentMembershipStatus(status);
        }
        _db.MemberMemberships.Add(membership);
        _db.Payments.Add(payment);
        return (membership, payment);
    }

    private string ResolveStatus(MembershipType type, DateTime startDate, DateTime expiration, decimal amountPaid, string? paymentStatus)
    {
        if (!PaymentStatus(paymentStatus).Equals("Paid", StringComparison.OrdinalIgnoreCase) && amountPaid < type.Price) return MembershipStatuses.PendingPayment;
        var today = _clock.Today;
        if (startDate.Date > today) return MembershipStatuses.Scheduled;
        if (type.PlanCategory == MembershipPlanCategories.WalkIn) return expiration.Date < today ? MembershipStatuses.WalkInCompleted : MembershipStatuses.Active;
        if (expiration.Date < today) return MembershipStatuses.Inactive;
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
            membership.UpdatedAt = _clock.Now;
            changed = true;
        }

        var activeMembers = _db.Members
            .Include(member => member.CurrentMembership)
            .Where(member => !member.IsArchived && member.CurrentMembership != null)
            .ToList();
        foreach (var member in activeMembers)
        {
            if (member.CurrentMembership is not null && member.CurrentMembership.ExpirationDate.Date >= _clock.Today)
            {
                var shouldBeActive = IsCurrentMembershipStatus(member.CurrentMembership.Status);
                if (member.IsActive != shouldBeActive)
                {
                    member.IsActive = shouldBeActive;
                    changed = true;
                }
                continue;
            }
            var nextMembership = _db.MemberMemberships
                .Include(membership => membership.MembershipType)
                .Where(membership => membership.MemberId == member.Id && membership.IsActive && membership.Status != MembershipStatuses.Cancelled && membership.ExpirationDate.Date >= _clock.Today)
                .OrderBy(membership => membership.StartDate)
                .FirstOrDefault();
            if (nextMembership is null)
            {
                if (member.IsActive)
                {
                    member.IsActive = false;
                    changed = true;
                }
                continue;
            }

            member.CurrentMembershipId = nextMembership.Id;
            member.CurrentMembership = nextMembership;
            member.MembershipTypeId = nextMembership.MembershipTypeId;
            member.CurrentMembershipType = nextMembership.MembershipType;
            member.MembershipType = nextMembership.MembershipTypeNameSnapshot;
            member.StartDate = nextMembership.StartDate;
            member.ExpirationDate = nextMembership.ExpirationDate;
            member.IsActive = IsCurrentMembershipStatus(nextMembership.Status);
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
        if (!IsAllowedPaymentType(form.PaymentType)) errors["PaymentType"] = ["Select a valid payment method."];
        else
        {
            if (IsCashPayment(form.PaymentType) && form.AmountPaid <= 0) errors["AmountPaid"] = ["Cash received must be greater than zero."];
            foreach (var error in ValidatePaymentMethod(PaymentType(form.PaymentType), form.GCashReferenceNumber, "GCashReferenceNumber")) errors[error.Key] = error.Value;
        }
        return errors;
    }

    private static Dictionary<string, string[]> ValidateRenewal(int memberId, int membershipTypeId, decimal amountPaid, string? paymentType, string? gCashReferenceNumber)
    {
        var errors = new Dictionary<string, string[]>();
        if (memberId <= 0) errors["memberId"] = ["Member is required."];
        if (membershipTypeId <= 0) errors["membershipTypeId"] = ["Membership type is required."];
        if (!IsAllowedPaymentType(paymentType)) errors["paymentType"] = ["Select a valid payment method."];
        else
        {
            var normalizedPaymentType = PaymentType(paymentType);
            if (IsCashPayment(normalizedPaymentType) && amountPaid <= 0) errors["amountPaid"] = ["Cash received must be greater than zero."];
            foreach (var error in ValidatePaymentMethod(normalizedPaymentType, gCashReferenceNumber, "gCashReferenceNumber")) errors[error.Key] = error.Value;
        }
        return errors;
    }

    private bool MembershipPeriodOverlaps(int memberId, DateTime startDate, DateTime expirationDate) =>
        _db.MemberMemberships.Any(membership =>
            membership.MemberId == memberId &&
            membership.Status != MembershipStatuses.Cancelled &&
            membership.StartDate.Date <= expirationDate.Date &&
            startDate.Date <= membership.ExpirationDate.Date);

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
        member.BirthDate = form.BirthDate?.Date ?? _clock.Today;
        member.ContactNumber = Clean(form.ContactNumber);
        member.Address = Clean(form.Address);
    }

    private string GenerateNextMemberCode()
    {
        LogInvalidMemberCodes();
        var next = GetNextMemberNumberFromCurrentMembers();
        SyncMemberNumberSequence(next + 1);
        var candidate = FormatMemberCode(next);
        while (_db.Members.Any(item => item.MemberCode == candidate))
        {
            next++;
            SyncMemberNumberSequence(next + 1);
            candidate = FormatMemberCode(next);
        }

        return candidate;
    }

    private int GetNextMemberNumberFromCurrentMembers()
    {
        var highestCurrentMemberNumber = _db.Members
            .AsNoTracking()
            .Select(item => item.MemberCode)
            .AsEnumerable()
            .Select(MemberNumber)
            .DefaultIfEmpty(0)
            .Max();

        return highestCurrentMemberNumber > 0 ? highestCurrentMemberNumber + 1 : 1;
    }

    private void SyncMemberNumberSequence(int nextAvailableValue)
    {
        var connection = _db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose) connection.Open();
        try
        {
            using var command = connection.CreateCommand();
            command.Transaction = _db.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = """
                SET NOCOUNT ON;

                IF OBJECT_ID(N'dbo.MemberNumberSequence', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.MemberNumberSequence
                    (
                        SequenceName nvarchar(50) NOT NULL CONSTRAINT PK_MemberNumberSequence PRIMARY KEY,
                        NextValue int NOT NULL
                    );
                END;

                DECLARE @currentNextValue int = @nextValue;

                IF EXISTS (SELECT 1 FROM dbo.MemberNumberSequence WITH (UPDLOCK, HOLDLOCK) WHERE SequenceName = N'MemberCode')
                BEGIN
                    UPDATE dbo.MemberNumberSequence
                    SET NextValue = @currentNextValue
                    WHERE SequenceName = N'MemberCode';
                END
                ELSE
                BEGIN
                    INSERT dbo.MemberNumberSequence (SequenceName, NextValue)
                    VALUES (N'MemberCode', @currentNextValue);
                END;

                SELECT @currentNextValue;
                """;

            var nextValueParameter = command.CreateParameter();
            nextValueParameter.ParameterName = "@nextValue";
            nextValueParameter.Value = nextAvailableValue;
            command.Parameters.Add(nextValueParameter);
            command.ExecuteScalar();
        }
        finally
        {
            if (shouldClose) connection.Close();
        }
    }

    private void LogInvalidMemberCodes()
    {
        var invalidCodes = _db.Members
            .AsNoTracking()
            .Select(item => item.MemberCode)
            .AsEnumerable()
            .Where(code => !string.IsNullOrWhiteSpace(code) && MemberNumber(code) == 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (invalidCodes.Count > 0) _logger.LogWarning("Ignored invalid member codes while generating the next Member ID: {MemberCodes}", string.Join(", ", invalidCodes));
    }

    private void AcquireMemberCodeGenerationLock() => _db.Database.ExecuteSqlRaw(@"
DECLARE @lockResult int;
EXEC @lockResult = sys.sp_getapplock
    @Resource = N'RMJHR.MemberCodeGeneration',
    @LockMode = N'Exclusive',
    @LockOwner = N'Transaction',
    @LockTimeout = 10000;
IF @lockResult < 0 THROW 51002, 'Member ID generation is busy.', 1;");

    private void AcquireRenewalLock(int memberId)
    {
        var lockName = $"RMJHR.MemberRenewal.{memberId}";
        _db.Database.ExecuteSqlInterpolated($@"
DECLARE @lockResult int;
EXEC @lockResult = sys.sp_getapplock
    @Resource = {lockName},
    @LockMode = N'Exclusive',
    @LockOwner = N'Transaction',
    @LockTimeout = 10000;
IF @lockResult < 0 THROW 51003, 'Membership renewal is busy.', 1;");
    }

    private static int MemberNumber(string? value)
    {
        var code = value?.Trim();
        return code is { Length: 8 } &&
            code.StartsWith("MBR-", StringComparison.OrdinalIgnoreCase) &&
            code[4..].All(char.IsDigit) &&
            int.TryParse(code[4..], out var number)
            ? number
            : 0;
    }

    private static string FormatMemberCode(int sequenceNumber) => $"MBR-{sequenceNumber:D4}";

    private void SyncMemberNumberSequenceToCurrentMembers() => SyncMemberNumberSequence(GetNextMemberNumberFromCurrentMembers());

    private int[] BuildWeeklyAttendance()
    {
        var today = _clock.Today;
        var days = Enumerable.Range(0, 7).Select(offset => today.AddDays(offset - 6)).ToArray();
        if (!_db.Attendance.Any()) return new int[7];
        return days.Select(day => _db.Attendance.Count(attendance => attendance.Date.Date == day.Date)).ToArray();
    }

    private Dictionary<int, int> GetCurrentWalkInActiveCounts(IReadOnlyCollection<int> membershipTypeIds)
    {
        if (membershipTypeIds.Count == 0) return new Dictionary<int, int>();

        var today = _clock.Today;
        var tomorrow = today.AddDays(1);

        return _db.WalkInTransactions
            .AsNoTracking()
            .Where(transaction =>
                membershipTypeIds.Contains(transaction.MembershipTypeId) &&
                transaction.WalkInDate >= today &&
                transaction.WalkInDate < tomorrow &&
                transaction.Payment != null &&
                transaction.Payment.Status == DefaultPaymentStatus)
            .GroupBy(transaction => transaction.MembershipTypeId)
            .Select(group => new { MembershipTypeId = group.Key, ActiveMembers = group.Count() })
            .ToDictionary(item => item.MembershipTypeId, item => item.ActiveMembers);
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
        item.PlanCategory == MembershipPlanCategories.WalkIn
            ? GetCurrentWalkInActiveCounts([item.Id]).GetValueOrDefault(item.Id)
            : _db.MemberMemberships.Count(membership => membership.MembershipTypeId == item.Id && membership.IsActive && (membership.Status == MembershipStatuses.Active || membership.Status == MembershipStatuses.NearExpiry)),
        item.PlanCategory != MembershipPlanCategories.WalkIn && !_db.MemberMemberships.Any(membership => membership.MembershipTypeId == item.Id) && !_db.Members.Any(member => member.MembershipTypeId == item.Id) && !_db.Payments.Any(payment => payment.MembershipTypeId == item.Id),
        item.RowVersion ?? Array.Empty<byte>());

    private MembershipReceiptSummary ToReceipt(Member? member, MemberMembership? membership, Payment payment, string previousMembershipType = "")
    {
        var membershipPrice = decimal.Round(membership?.PriceSnapshot ?? payment.PriceSnapshot, 2);
        var amountPaid = decimal.Round(payment.Amount, 2);
        var cashReceived = decimal.Round(IsCashPayment(payment.PaymentType) && payment.CashReceived <= 0 ? payment.Amount : payment.CashReceived, 2);
        var changeAmount = decimal.Round(payment.ChangeAmount < 0 ? 0 : payment.ChangeAmount, 2);
        var membershipType = membership?.MembershipTypeNameSnapshot ?? payment.MembershipTypeNameSnapshot;
        var duration = membership is not null
            ? MembershipDurationLabel(membership)
            : payment.MembershipType is null ? "1 Day" : MembershipDurationLabel(payment.MembershipType);
        return new MembershipReceiptSummary(
            GymName,
            ReceiptNumber(payment.Id),
            $"TXN-{payment.Id:D6}",
            payment.PaymentDate,
            member?.MemberCode ?? string.Empty,
            member is null ? (payment.CustomerName ?? "Walk-In Customer") : $"{member.FirstName} {member.LastName}".Trim(),
            member?.ContactNumber ?? payment.ContactNumber ?? string.Empty,
            previousMembershipType,
            membershipType,
            duration,
            membership?.StartDate ?? payment.PaymentDate,
            membership?.ExpirationDate ?? payment.PaymentDate.Date,
            membershipPrice,
            0m,
            0m,
            membershipPrice,
            membershipPrice,
            amountPaid,
            cashReceived,
            changeAmount,
            payment.Status,
            payment.PaymentType,
            payment.GCashReferenceNumber ?? string.Empty,
            DisplayStaffName(payment.ProcessedByUserId),
            "Thank you for choosing RMJHR Gym!");
    }

    private SalesReportRow ToSalesReportRow(Payment payment)
    {
        var transactionType = payment.MemberId is null
            ? "Walk-In"
            : IsFirstMemberPayment(payment) ? "Registration" : "Renewal";
        var amount = decimal.Round(payment.Amount, 2);
        var cashReceived = decimal.Round(IsCashPayment(payment.PaymentType) && payment.CashReceived <= 0 ? payment.Amount : payment.CashReceived, 2);
        var changeAmount = decimal.Round(payment.ChangeAmount < 0 ? 0 : payment.ChangeAmount, 2);
        return new SalesReportRow(
            payment.Id,
            ReceiptNumber(payment.Id),
            payment.PaymentDate,
            transactionType,
            payment.Member is null ? payment.CustomerName ?? "Walk-In Customer" : $"{payment.Member.FirstName} {payment.Member.LastName}".Trim(),
            payment.Member?.MemberCode ?? string.Empty,
            string.IsNullOrWhiteSpace(payment.MembershipTypeNameSnapshot) ? payment.MembershipType?.Name ?? "-" : payment.MembershipTypeNameSnapshot,
            amount,
            amount,
            cashReceived,
            changeAmount,
            payment.PaymentType,
            payment.GCashReferenceNumber ?? string.Empty,
            payment.Status,
            DisplayStaffName(payment.ProcessedByUserId));
    }

    private bool IsFirstMemberPayment(Payment payment)
    {
        if (payment.MemberId is null) return false;
        return !_db.Payments.AsNoTracking().Any(item =>
            item.MemberId == payment.MemberId &&
            item.Id != payment.Id &&
            item.Status != "Voided" &&
            item.PaymentDate < payment.PaymentDate);
    }

    private static (decimal AmountPaid, decimal CashReceived, decimal ChangeAmount, bool IsSufficient) CalculatePaymentAmounts(decimal amountDue, decimal cashReceived, string? paymentType)
    {
        var due = decimal.Round(amountDue, 2);
        if (IsGCashPayment(paymentType)) return (due, 0m, 0m, true);
        var tendered = decimal.Round(cashReceived, 2);
        if (tendered < due) return (0m, tendered, 0m, false);
        return (due, tendered, decimal.Round(tendered - due, 2), true);
    }

    private static string ReceiptNumber(int paymentId) => $"RCP-{paymentId:D6}";

    private static string MembershipDurationLabel(MemberMembership membership)
    {
        var totalDays = (membership.ExpirationDate.Date - membership.StartDate.Date).Days + 1;
        return totalDays == 1 ? "1 Day" : $"{totalDays} Days";
    }

    private static string MembershipDurationLabel(MembershipType membershipType)
    {
        return membershipType.DurationValue switch
        {
            1 when string.Equals(membershipType.DurationUnit, MembershipDurationUnits.Day, StringComparison.OrdinalIgnoreCase) => "1 Day",
            1 when string.Equals(membershipType.DurationUnit, MembershipDurationUnits.Week, StringComparison.OrdinalIgnoreCase) => "1 Week",
            1 when string.Equals(membershipType.DurationUnit, MembershipDurationUnits.Month, StringComparison.OrdinalIgnoreCase) => "1 Month",
            1 when string.Equals(membershipType.DurationUnit, MembershipDurationUnits.Year, StringComparison.OrdinalIgnoreCase) => "1 Year",
            _ => $"{membershipType.DurationValue} {membershipType.DurationUnit}{(membershipType.DurationValue == 1 ? string.Empty : "s")}"
        };
    }

    private Dictionary<string, string[]> ValidateWalkInPayment(WalkInPaymentForm form)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(form.CustomerName)) errors["CustomerName"] = ["Customer name is required."];
        if (form.WalkInDate is null) errors["WalkInDate"] = ["Walk-In date is required."];
        if (form.MembershipTypeId <= 0) errors["MembershipTypeId"] = ["Walk-In plan is required."];
        if (!IsAllowedPaymentType(form.PaymentType)) errors["PaymentType"] = ["Select a valid payment method."];
        else
        {
            if (IsCashPayment(form.PaymentType) && form.AmountPaid <= 0) errors["AmountPaid"] = ["Cash received must be greater than zero."];
            foreach (var error in ValidatePaymentMethod(PaymentType(form.PaymentType), form.GCashReferenceNumber, "GCashReferenceNumber")) errors[error.Key] = error.Value;
        }
        return errors;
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
            current?.PaymentStatus ?? string.Empty,
            member.IsArchived);
    }

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;

    private static string PaymentStatus(string? value) => string.IsNullOrWhiteSpace(value) ? "Paid" : value.Trim();

    private static string PaymentType(string? value)
    {
        var trimmed = Clean(value);
        return string.Equals(trimmed, GCashPaymentType, StringComparison.OrdinalIgnoreCase) ? GCashPaymentType : DefaultPaymentType;
    }

    private static bool IsAllowedPaymentType(string? value)
    {
        var trimmed = Clean(value);
        return string.IsNullOrWhiteSpace(trimmed) ||
               string.Equals(trimmed, DefaultPaymentType, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, GCashPaymentType, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCashPayment(string? paymentType) => string.Equals(PaymentType(paymentType), DefaultPaymentType, StringComparison.OrdinalIgnoreCase);

    private static bool IsGCashPayment(string? paymentType) => string.Equals(PaymentType(paymentType), GCashPaymentType, StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, string[]> ValidatePaymentMethod(string paymentType, string? gCashReferenceNumber, string key)
    {
        var errors = new Dictionary<string, string[]>();
        var reference = NormalizeOptional(gCashReferenceNumber);
        if (IsGCashPayment(paymentType))
        {
            if (string.IsNullOrWhiteSpace(reference)) errors[key] = ["GCash reference number is required."];
            else if (reference.Length > GCashReferenceMaxLength) errors[key] = [$"GCash reference number cannot exceed {GCashReferenceMaxLength} characters."];
        }

        return errors;
    }

    private bool GCashReferenceAlreadyUsed(string? gCashReferenceNumber)
    {
        var reference = NormalizeOptional(gCashReferenceNumber);
        return !string.IsNullOrWhiteSpace(reference) &&
               _db.Payments.Any(payment =>
                   payment.GCashReferenceNumber == reference &&
                   payment.Status != "Voided" &&
                   payment.Status != "Cancelled");
    }

    private static bool IsCurrentMembershipStatus(string status) => status is MembershipStatuses.Active or MembershipStatuses.NearExpiry;

    private bool PotentialDuplicateMemberExists(MemberEnrollmentForm form)
    {
        var firstName = Clean(form.FirstName).ToUpper();
        var lastName = Clean(form.LastName).ToUpper();
        var contactNumber = Clean(form.ContactNumber);
        var birthDate = form.BirthDate?.Date;

        return _db.Members.Any(member => !member.IsArchived &&
            ((!string.IsNullOrWhiteSpace(contactNumber) && member.ContactNumber == contactNumber) ||
             (member.FirstName.ToUpper() == firstName &&
              member.LastName.ToUpper() == lastName &&
              (!birthDate.HasValue || member.BirthDate == birthDate.Value))));
    }

    private static string? NormalizeOptional(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    private static string MemberRegistrationError(Exception exception)
    {
        var message = exception.GetBaseException().Message;
        if (message.Contains("IX_Members_MemberCode", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("CK_Members_MemberCode_Format", StringComparison.OrdinalIgnoreCase))
        {
            return "The generated Member ID already exists. Member registration could not be completed. Please try again.";
        }

        if (message.Contains("Member ID generation is busy", StringComparison.OrdinalIgnoreCase))
        {
            return "Unable to generate a unique Member ID. Please try again.";
        }

        return "Member registration could not be completed. Please try again.";
    }

    private static string PaymentProcessingError(Exception exception, string fallback)
    {
        var registrationError = MemberRegistrationError(exception);
        if (registrationError != "Member registration could not be completed. Please try again.") return registrationError;
        return DatabaseError(exception).Contains("IX_Payments_GCashReferenceNumber", StringComparison.OrdinalIgnoreCase)
            ? "This GCash reference number has already been used."
            : fallback;
    }

    private static string DatabaseError(Exception exception) => exception.GetBaseException().Message;

    private string DisplayStaffName(string? userName)
    {
        var normalized = userName?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Equals("System", StringComparison.OrdinalIgnoreCase))
            return AppRoles.AdminLabel;
        if (StaffDisplayName.IsKnownAdminAlias(normalized)) return AppRoles.AdminLabel;

        var matchedUser = _db.Users.AsNoTracking().FirstOrDefault(user =>
            user.Username == normalized ||
            user.Email == normalized ||
            user.FullName == normalized);
        if (matchedUser is not null)
            return StaffDisplayName.RoleLabel(matchedUser.Role);

        // Member details belong to the membership module. Legacy role labels
        // without an account link must not retain the old equipment attribution.
        return AppRoles.PaymentsMembershipStaffLabel;
    }

    private string UserName(string? userName)
    {
        return MembershipAuditRole(userName);
    }

    // Membership and payment audit columns store a role label, never an account name.
    // The fallback is the membership role because this service is only used by the
    // membership/payment workflows.
    private string MembershipAuditRole(string? value)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Equals("System", StringComparison.OrdinalIgnoreCase))
            return AppRoles.AdminLabel;
        if (StaffDisplayName.IsKnownAdminAlias(normalized)) return AppRoles.AdminLabel;

        var matchedUser = _db.Users.AsNoTracking().FirstOrDefault(user =>
            user.Username == normalized ||
            user.Email == normalized ||
            user.FullName == normalized);
        if (matchedUser is not null)
            return StaffDisplayName.RoleLabel(matchedUser.Role);

        return StaffDisplayName.IsRoleDisplayLabel(normalized)
            ? StaffDisplayName.RoleLabel(normalized)
            : AppRoles.PaymentsMembershipStaffLabel;
    }
}













