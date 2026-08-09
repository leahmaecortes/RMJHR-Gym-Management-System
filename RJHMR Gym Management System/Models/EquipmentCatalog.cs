using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Models;

// Compatibility facade retained for callers outside Razor Page dependency injection.
public static class EquipmentCatalog
{
    private static IEquipmentService? _service;

    public static void Configure(IEquipmentService service) => _service = service;

    private static IEquipmentService Service => _service
        ?? throw new InvalidOperationException("The equipment service has not been configured.");

    public static List<Equipment> GetSnapshot() => Service.GetEquipmentManagementData().Items.ToList();
    public static Equipment? Find(string id) => Service.GetById(id);
    public static bool NameExists(string name, string? excludingId = null) => Service.NameExists(name, excludingId);

    public static bool Add(string name)
    {
        var category = Service.GetActiveCategories().FirstOrDefault();
        return category is not null && Service.Add(name, string.Empty, category.CategoryId).Success;
    }

    public static bool Update(Equipment updatedItem) =>
        Service.Update(updatedItem.EquipmentId, updatedItem.EquipmentName, updatedItem.Description, updatedItem.CategoryId, updatedItem.TotalQuantity).Success;

    public static bool UpdateNameAndTotal(string id, string name, int totalQuantity, out string errorMessage)
    {
        var existing = Service.GetById(id);
        var result = existing is null
            ? new EquipmentOperationResult(false, "The selected equipment was not found.")
            : Service.Update(id, name, existing.Description, existing.CategoryId, totalQuantity);
        errorMessage = result.Success ? string.Empty : result.Message;
        return result.Success;
    }

    public static bool TrySendToRepair(string id, int quantity, out string errorMessage)
    {
        var result = Service.SendToRepair(id, quantity);
        errorMessage = result.Message;
        return result.Success;
    }

    public static bool TryMarkAsRepaired(string id, int quantity, out string errorMessage)
    {
        var result = Service.MarkAsRepaired(id, quantity);
        errorMessage = result.Message;
        return result.Success;
    }

    public static bool TryMarkAsDamaged(string id, int quantity, out string errorMessage)
    {
        var result = Service.MarkAsDamaged(id, quantity);
        errorMessage = result.Message;
        return result.Success;
    }

    public static bool TryMarkAsBroken(string id, int quantity, out string errorMessage)
    {
        var result = Service.MarkAsBroken(id, quantity);
        errorMessage = result.Message;
        return result.Success;
    }

    public static bool SetInventoryTotal(string id, int totalQuantity) =>
        Service.SetTotalFromInventory(id, totalQuantity).Success;

    public static bool Delete(string id) => Service.Delete(id).Success;
}
