namespace GymManagement.Models
{
    public static class EquipmentCatalog
    {
        private static readonly object StoreLock = new();

        private static readonly List<Equipment> Items = new()
        {
            new() { Id = "EQP-000001", Name = "Treadmill", Brand = "LifeFitness", Model = "TR-9000", Condition = "Good", Status = "Active", Location = "Cardio Floor" },
            new() { Id = "EQP-000002", Name = "Dumbbells Set", Brand = "IronCore", Model = "DB-SET", Condition = "Good", Status = "Active", Location = "Strength Floor" },
            new() { Id = "EQP-000003", Name = "Bench Press", Brand = "PowerGym", Model = "BP-200", Condition = "Good", Status = "Active", Location = "Strength Floor" },
            new() { Id = "EQP-000004", Name = "Cable Machine", Brand = "MotionPro", Model = "CM-500", Condition = "Needs Repair", Status = "Under Maintenance", Location = "Strength Floor" },
            new() { Id = "EQP-000005", Name = "Yoga Mat", Brand = "ZenCore", Model = "YM-01", Condition = "Good", Status = "Active", Location = "Studio A" },
            new() { Id = "EQP-000006", Name = "Resistance Bands", Brand = "FlexFit", Model = "RB-SET", Condition = "Damaged", Status = "Retired", Location = "Storage C" }
        };

        public static List<Equipment> GetSnapshot()
        {
            lock (StoreLock)
            {
                return Items.Select(Clone).ToList();
            }
        }

        public static Equipment? Find(string id)
        {
            lock (StoreLock)
            {
                var item = Items.FirstOrDefault(entry => entry.Id == id);
                return item == null ? null : Clone(item);
            }
        }

        public static string GenerateNextId()
        {
            lock (StoreLock)
            {
                var maxNumber = Items
                    .Select(item => item.Id.Replace("EQP-", string.Empty))
                    .Where(value => value.Length == 6 && int.TryParse(value, out _))
                    .Select(int.Parse)
                    .DefaultIfEmpty(0)
                    .Max();

                return $"EQP-{maxNumber + 1:D6}";
            }
        }

        public static void Add(Equipment item)
        {
            lock (StoreLock)
            {
                Items.Add(Clone(item));
            }
        }

        public static bool Update(Equipment updatedItem)
        {
            lock (StoreLock)
            {
                var item = Items.FirstOrDefault(entry => entry.Id == updatedItem.Id);
                if (item == null)
                {
                    return false;
                }

                item.Name = updatedItem.Name;
                item.Condition = updatedItem.Condition;
                item.Brand = updatedItem.Brand;
                item.Model = updatedItem.Model;
                item.Description = updatedItem.Description;
                item.Status = updatedItem.Status;
                item.PurchaseDate = updatedItem.PurchaseDate;
                item.Location = updatedItem.Location;
                item.Notes = updatedItem.Notes;
                item.Image = updatedItem.Image;
                return true;
            }
        }

        public static bool Delete(string id)
        {
            lock (StoreLock)
            {
                var item = Items.FirstOrDefault(entry => entry.Id == id);
                return item != null && Items.Remove(item);
            }
        }

        private static Equipment Clone(Equipment item)
        {
            return new Equipment
            {
                Id = item.Id,
                Name = item.Name,
                Condition = item.Condition,
                Brand = item.Brand,
                Model = item.Model,
                Description = item.Description,
                Status = item.Status,
                PurchaseDate = item.PurchaseDate,
                Location = item.Location,
                Notes = item.Notes,
                Image = item.Image
            };
        }
    }
}
