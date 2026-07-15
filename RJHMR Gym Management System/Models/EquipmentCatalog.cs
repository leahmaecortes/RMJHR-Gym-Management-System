namespace RJHMR_Gym_Management_System.Models
{
    public static class EquipmentCatalog
    {
        private static readonly object StoreLock = new();

        private static readonly List<Equipment> Items = new();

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
                    .Select(item => item.Id.StartsWith("EQ-", StringComparison.OrdinalIgnoreCase)
                        ? item.Id[3..]
                        : item.Id.StartsWith("EQP-", StringComparison.OrdinalIgnoreCase)
                            ? item.Id[4..]
                            : string.Empty)
                    .Where(value => int.TryParse(value, out _))
                    .Select(int.Parse)
                    .DefaultIfEmpty(0)
                    .Max();

                return $"EQ-{maxNumber + 1:D3}";
            }
        }

        public static bool NameExists(string name, string? excludingId = null)
        {
            lock (StoreLock)
            {
                return Items.Any(item =>
                    !string.Equals(item.Id, excludingId, StringComparison.OrdinalIgnoreCase) &&
                    item.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            }
        }

        public static bool Add(Equipment item)
        {
            lock (StoreLock)
            {
                if (Items.Any(existingItem => existingItem.Name.Equals(item.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    return false;
                }

                Items.Add(Clone(item));
                return true;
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
