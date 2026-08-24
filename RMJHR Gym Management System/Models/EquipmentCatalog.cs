using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Models;

// Compatibility class that keeps old callers working while using the Equipment Service
public static class EquipmentCatalog
{
    // Stores the equipment service used by this class
    private static IEquipmentService? _service;

    // Sets the equipment service connection
    public static void Configure(IEquipmentService service) => _service = service;

    // Gets the service instance.
    // Throws an error if the service is not configured yet
    private static IEquipmentService Service => _service
        ?? throw new InvalidOperationException("The equipment service has not been configured.");

    // Gets the current list of equipment from the service
    public static List<Equipment> GetSnapshot() => Service.GetEquipmentManagementData().Items.ToList();
    // Finds equipment by ID
    public static Equipment? Find(string id) => Service.GetById(id);
    // Checks if an equipment name already exists
    public static bool NameExists(string name, string? excludingId = null) => Service.NameExists(name, excludingId);

    // Adds new equipment using an active category
    public static bool Add(string name)
    {
        var category = Service.GetActiveCategories().FirstOrDefault();
        return category is not null && Service.Add(name, string.Empty, category.CategoryId).Success;
    }

    // Updates equipment details
    public static bool Update(Equipment updatedItem) =>
        Service.Update(updatedItem.EquipmentId, updatedItem.EquipmentName, updatedItem.Description, updatedItem.CategoryId, updatedItem.TotalQuantity).Success;

    // Updates equipment name and quantity
    public static bool UpdateNameAndTotal(string id, string name, int totalQuantity, out string errorMessage)
    {
        // Gets the current equipment record
        var existing = Service.GetById(id);

        // Updates if found, otherwise returns an error
        var result = existing is null
            ? new EquipmentOperationResult(false, "The selected equipment was not found.")
            : Service.Update(id, name, existing.Description, existing.CategoryId, totalQuantity);
        errorMessage = result.Success ? string.Empty : result.Message;
        return result.Success;
    }

    // Sends equipment quantity to repair
    public static bool TrySendToRepair(string id, int quantity, out string errorMessage)
    {
        var result = Service.SendToRepair(id, quantity);
        errorMessage = result.Message;
        return result.Success;
    }

    // Marks equipment quantity as repaired
    public static bool TryMarkAsRepaired(string id, int quantity, out string errorMessage)
    {
        var result = Service.MarkAsRepaired(id, quantity);
        errorMessage = result.Message;
        return result.Success;
    }

    // Marks equipment quantity as damaged
    public static bool TryMarkAsDamaged(string id, int quantity, out string errorMessage)
    {
        var result = Service.MarkAsDamaged(id, quantity);
        errorMessage = result.Message;
        return result.Success;
    }

    // Marks equipment quantity as broken
    public static bool TryMarkAsBroken(string id, int quantity, out string errorMessage)
    {
        var result = Service.MarkAsBroken(id, quantity);
        errorMessage = result.Message;
        return result.Success;
    }

    // Updates total inventory quantity
    public static bool SetInventoryTotal(string id, int totalQuantity) =>
        Service.SetTotalFromInventory(id, totalQuantity).Success;

    // Deletes equipment
    public static bool Delete(string id) => Service.Delete(id).Success;
}
