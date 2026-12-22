using System;
using System.Collections.Generic;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Volume-based warehouse supporting both raw parts (default 1,200 vol) and finished goods (default 600 vol).
    /// Enforces GDD v0.4 rules:
    /// - Order reservations cannot be consumed by other orders.
    /// - If capacity shrinks below current stock (e.g. staff departure), existing stock is preserved
    ///   while new intake is blocked until used volume drops below capacity.
    /// </summary>
    public sealed class WarehouseInventory
    {
        public const int DefaultRawMaterialCapacity = 1200;
        public const int DefaultShippingCapacity = 600;

        private sealed class StockEntry
        {
            public int TotalQuantity;
            public int VolumePerUnit;
            public double QualityWeightedSum;
            public double UnitCostWeightedSum;

            public int AverageQuality => TotalQuantity <= 0 ? 0 : (int)Math.Round(QualityWeightedSum / TotalQuantity);
            public double AverageUnitCost => TotalQuantity <= 0 ? 0.0 : UnitCostWeightedSum / TotalQuantity;
        }

        private readonly Dictionary<string, StockEntry> _items = new Dictionary<string, StockEntry>();
        private readonly Dictionary<string, Dictionary<string, int>> _reservationsByOrder = new Dictionary<string, Dictionary<string, int>>();
        private readonly Dictionary<string, int> _reservedTotalsByItem = new Dictionary<string, int>();

        private int _baseCapacity;
        private int _bonusCapacity;
        private int _usedVolume;

        public event Action OnInventoryChanged;

        public int BaseCapacity => _baseCapacity;
        public int BonusCapacity => _bonusCapacity;
        public int TotalCapacity => Math.Max(0, _baseCapacity + _bonusCapacity);
        public int UsedVolume => _usedVolume;
        public int FreeVolume => Math.Max(0, TotalCapacity - _usedVolume);
        public bool IsOverCapacity => _usedVolume > TotalCapacity;
        public int FillPercent => TotalCapacity <= 0 ? 100 : (int)Math.Min(100, Math.Round((double)_usedVolume * 100.0 / TotalCapacity));

        public WarehouseInventory(int baseCapacity)
        {
            _baseCapacity = Math.Max(0, baseCapacity);
        }

        public void SetBaseCapacity(int newBaseCapacity)
        {
            _baseCapacity = Math.Max(0, newBaseCapacity);
            OnInventoryChanged?.Invoke();
        }

        /// <summary>
        /// Updates staff-derived bonus capacity (e.g. Space Management skill).
        /// Existing stock is never deleted if capacity drops below UsedVolume.
        /// </summary>
        public void SetBonusCapacity(int newBonusCapacity)
        {
            _bonusCapacity = Math.Max(0, newBonusCapacity);
            OnInventoryChanged?.Invoke();
        }

        public bool CanAdd(int quantity, int volumePerUnit)
        {
            if (quantity <= 0) return true;
            if (IsOverCapacity) return false;
            int needed = quantity * Math.Max(1, volumePerUnit);
            return _usedVolume + needed <= TotalCapacity;
        }

        public bool TryAdd(string itemId, int quantity, int volumePerUnit, int quality, double unitCost = 0.0)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                return false;
            }

            int volUnit = Math.Max(1, volumePerUnit);
            if (!CanAdd(quantity, volUnit))
            {
                return false;
            }

            if (!_items.TryGetValue(itemId, out var entry))
            {
                entry = new StockEntry { VolumePerUnit = volUnit };
                _items[itemId] = entry;
            }

            entry.TotalQuantity += quantity;
            entry.QualityWeightedSum += (double)Math.Clamp(quality, 1, 100) * quantity;
            entry.UnitCostWeightedSum += Math.Max(0.0, unitCost) * quantity;
            _usedVolume += quantity * entry.VolumePerUnit;

            OnInventoryChanged?.Invoke();
            return true;
        }

        public int GetTotalQuantity(string itemId)
        {
            return _items.TryGetValue(itemId, out var entry) ? entry.TotalQuantity : 0;
        }

        public int GetReservedQuantity(string itemId)
        {
            return _reservedTotalsByItem.TryGetValue(itemId, out var qty) ? qty : 0;
        }

        public int GetUnreservedQuantity(string itemId)
        {
            return Math.Max(0, GetTotalQuantity(itemId) - GetReservedQuantity(itemId));
        }

        public int GetReservedForOrder(string orderId, string itemId)
        {
            if (_reservationsByOrder.TryGetValue(orderId, out var map) && map.TryGetValue(itemId, out var qty))
            {
                return qty;
            }
            return 0;
        }

        public int GetAverageQuality(string itemId)
        {
            return _items.TryGetValue(itemId, out var entry) ? entry.AverageQuality : 0;
        }

        public double GetTotalStockCostValue()
        {
            double sum = 0.0;
            foreach (var entry in _items.Values)
            {
                sum += entry.UnitCostWeightedSum;
            }
            return sum;
        }

        public bool TryReserve(string orderId, string itemId, int quantity)
        {
            if (string.IsNullOrEmpty(orderId) || string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                return false;
            }

            if (GetUnreservedQuantity(itemId) < quantity)
            {
                return false;
            }

            if (!_reservationsByOrder.TryGetValue(orderId, out var map))
            {
                map = new Dictionary<string, int>();
                _reservationsByOrder[orderId] = map;
            }

            map[itemId] = map.TryGetValue(itemId, out var cur) ? cur + quantity : quantity;
            _reservedTotalsByItem[itemId] = GetReservedQuantity(itemId) + quantity;
            OnInventoryChanged?.Invoke();
            return true;
        }

        public void ReleaseOrderReservations(string orderId)
        {
            if (string.IsNullOrEmpty(orderId) || !_reservationsByOrder.TryGetValue(orderId, out var map))
            {
                return;
            }

            foreach (var kvp in map)
            {
                int current = GetReservedQuantity(kvp.Key);
                int remaining = Math.Max(0, current - kvp.Value);
                if (remaining == 0) _reservedTotalsByItem.Remove(kvp.Key);
                else _reservedTotalsByItem[kvp.Key] = remaining;
            }

            _reservationsByOrder.Remove(orderId);
            OnInventoryChanged?.Invoke();
        }

        /// <summary>
        /// Consumes stock for a specific order, drawing first from its own reservations
        /// and then from unreserved stock (never touching another order's reservations).
        /// </summary>
        public bool TryConsumeForOrder(string orderId, string itemId, int quantity, out int averageQuality, out double averageUnitCost)
        {
            averageQuality = 0;
            averageUnitCost = 0.0;

            if (string.IsNullOrEmpty(itemId) || quantity <= 0 || !_items.TryGetValue(itemId, out var entry))
            {
                return false;
            }

            int orderReserved = !string.IsNullOrEmpty(orderId) ? GetReservedForOrder(orderId, itemId) : 0;
            int availableForThisOrder = orderReserved + GetUnreservedQuantity(itemId);
            if (availableForThisOrder < quantity)
            {
                return false;
            }

            averageQuality = entry.AverageQuality;
            averageUnitCost = entry.AverageUnitCost;

            int fromReserved = Math.Min(orderReserved, quantity);
            if (fromReserved > 0)
            {
                var map = _reservationsByOrder[orderId];
                int leftInOrder = map[itemId] - fromReserved;
                if (leftInOrder <= 0) map.Remove(itemId);
                else map[itemId] = leftInOrder;
                if (map.Count == 0) _reservationsByOrder.Remove(orderId);

                int leftTotal = Math.Max(0, GetReservedQuantity(itemId) - fromReserved);
                if (leftTotal == 0) _reservedTotalsByItem.Remove(itemId);
                else _reservedTotalsByItem[itemId] = leftTotal;
            }

            double avgQ = entry.QualityWeightedSum / entry.TotalQuantity;
            double avgC = entry.UnitCostWeightedSum / entry.TotalQuantity;

            entry.TotalQuantity -= quantity;
            entry.QualityWeightedSum = Math.Max(0.0, entry.QualityWeightedSum - avgQ * quantity);
            entry.UnitCostWeightedSum = Math.Max(0.0, entry.UnitCostWeightedSum - avgC * quantity);
            _usedVolume = Math.Max(0, _usedVolume - quantity * entry.VolumePerUnit);

            if (entry.TotalQuantity <= 0)
            {
                _items.Remove(itemId);
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        public List<SavedInventoryItem> ExportUnreservedSnapshot()
        {
            var list = new List<SavedInventoryItem>();
            foreach (var kvp in _items)
            {
                int avail = GetUnreservedQuantity(kvp.Key);
                if (avail <= 0) continue;
                list.Add(new SavedInventoryItem
                {
                    ItemId = kvp.Key,
                    Quantity = avail,
                    UnitVolume = kvp.Value.VolumePerUnit,
                    UnitCost = (int)Math.Round(kvp.Value.AverageUnitCost)
                });
            }
            return list;
        }

        public List<SavedInventoryItem> ExportTotalSnapshot()
        {
            var list = new List<SavedInventoryItem>();
            foreach (var kvp in _items)
            {
                if (kvp.Value.TotalQuantity <= 0) continue;
                list.Add(new SavedInventoryItem
                {
                    ItemId = kvp.Key,
                    Quantity = kvp.Value.TotalQuantity,
                    UnitVolume = kvp.Value.VolumePerUnit,
                    UnitCost = (int)Math.Round(kvp.Value.AverageUnitCost)
                });
            }
            return list;
        }

        public void ClearAndRestoreSnapshot(List<SavedInventoryItem> items)
        {
            _items.Clear();
            _reservedTotalsByItem.Clear();
            _reservationsByOrder.Clear();
            _usedVolume = 0;

            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i];
                    if (it != null && it.Quantity > 0)
                    {
                        TryAdd(it.ItemId, it.Quantity, Math.Max(1, it.UnitVolume), 75, it.UnitCost);
                    }
                }
            }

            OnInventoryChanged?.Invoke();
        }
    }
}
