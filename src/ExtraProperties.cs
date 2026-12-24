using System;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace UIFixes;

// Attaches data to game objects. The wrapper around a game object can be collected and made again while the object
// itself lives on, so unlike ConditionalWeakTable this goes by the object behind the wrapper.
internal class NativeWeakTable<TValue> where TValue : class, new()
{
    private const int MinimumCleanup = 64;

    private readonly struct Entry(IntPtr weakHandle, TValue value)
    {
        public readonly IntPtr WeakHandle = weakHandle;
        public readonly TValue Value = value;
    }

    private readonly Dictionary<IntPtr, Entry> _entries = [];
    private int _nextCleanup = MinimumCleanup;

    // Null if nothing was attached
    public TValue GetValue(object key)
    {
        IntPtr pointer = ((Il2CppObjectBase)key).Pointer;
        return _entries.TryGetValue(pointer, out Entry entry) && IsAlive(pointer, entry) ? entry.Value : null;
    }

    public TValue GetOrCreateValue(object key)
    {
        TValue value = GetValue(key);
        if (value != null)
        {
            return value;
        }

        if (_entries.Count >= _nextCleanup)
        {
            Cleanup();
        }

        IntPtr pointer = ((Il2CppObjectBase)key).Pointer;
        if (_entries.TryGetValue(pointer, out Entry stale))
        {
            IL2CPP.il2cpp_gchandle_free(stale.WeakHandle);
        }

        value = new TValue();
        _entries[pointer] = new Entry(IL2CPP.il2cpp_gchandle_new_weakref(pointer, false), value);
        return value;
    }

    // The handle lets go when its object is collected, even if a new object has the same address by now
    private static bool IsAlive(IntPtr pointer, Entry entry) => IL2CPP.il2cpp_gchandle_get_target(entry.WeakHandle) == pointer;

    private void Cleanup()
    {
        foreach (var (pointer, entry) in _entries.Where(e => !IsAlive(e.Key, e.Value)).ToArray())
        {
            IL2CPP.il2cpp_gchandle_free(entry.WeakHandle);
            _entries.Remove(pointer);
        }

        _nextCleanup = Math.Max(MinimumCleanup, _entries.Count * 2);
    }
}

public static class ExtraItemProperties
{
    private static readonly NativeWeakTable<Properties> PropertiesTable = new();

    private class Properties
    {
        public bool Reordered = false;
    }

    public static bool GetReordered(this Item item) => PropertiesTable.GetValue(item)?.Reordered ?? false;
    public static void SetReordered(this Item item, bool value) => PropertiesTable.GetOrCreateValue(item).Reordered = value;
}

public static class ExtraTemplatedGridsViewProperties
{
    private static readonly NativeWeakTable<Properties> PropertiesTable = new();

    private class Properties
    {
        public bool Reordered = false;
    }

    public static bool GetReordered(this TemplatedGridsView gridsView) => PropertiesTable.GetValue(gridsView)?.Reordered ?? false;
    public static void SetReordered(this TemplatedGridsView gridsView, bool value) => PropertiesTable.GetOrCreateValue(gridsView).Reordered = value;
}

public static class ExtraRagfairOfferItemViewProperties
{
    private static readonly NativeWeakTable<Properties> PropertiesTable = new();

    private class Properties
    {
        public Vector2? SizeOverride = null;
        public bool ShowCaption = false;
        public string Inscription = null;
        public string Count = null;
        public string Tooltip = null;
    }

    public static Vector2? GetSizeOverride(this RagfairOfferItemView itemView) => PropertiesTable.GetValue(itemView)?.SizeOverride;
    public static void SetSizeOverride(this RagfairOfferItemView itemView, Vector2 value) => PropertiesTable.GetOrCreateValue(itemView).SizeOverride = value;

    public static bool GetShowCaption(this RagfairOfferItemView itemView) => PropertiesTable.GetValue(itemView)?.ShowCaption ?? false;
    public static void SetShowCaption(this RagfairOfferItemView itemView, bool value) => PropertiesTable.GetOrCreateValue(itemView).ShowCaption = value;

    public static string GetInscription(this RagfairOfferItemView itemView) => PropertiesTable.GetValue(itemView)?.Inscription;
    public static void SetInscription(this RagfairOfferItemView itemView, string value) => PropertiesTable.GetOrCreateValue(itemView).Inscription = value;

    public static string GetCount(this RagfairOfferItemView itemView) => PropertiesTable.GetValue(itemView)?.Count;
    public static void SetCount(this RagfairOfferItemView itemView, string value) => PropertiesTable.GetOrCreateValue(itemView).Count = value;

    public static string GetTooltip(this RagfairOfferItemView itemView) => PropertiesTable.GetValue(itemView)?.Tooltip;
    public static void SetTooltip(this RagfairOfferItemView itemView, string value) => PropertiesTable.GetOrCreateValue(itemView).Tooltip = value;

}

public static class ExtraItemViewStatsProperties
{
    private static readonly NativeWeakTable<Properties> PropertiesTable = new();

    private class Properties
    {
        public bool HideMods = false;
    }

    public static bool GetHideMods(this ItemViewStats itemViewStats) => PropertiesTable.GetValue(itemViewStats)?.HideMods ?? false;
    public static void SetHideMods(this ItemViewStats itemViewStats, bool value) => PropertiesTable.GetOrCreateValue(itemViewStats).HideMods = value;
}

public static class ExtraOperationProperties
{
    private static readonly NativeWeakTable<Properties> PropertiesTable = new();

    private class Properties
    {
        public MoveResult ExtraMoveOperation;
    }

    public static MoveResult GetExtraMoveOperation(this IOperationResult op) => PropertiesTable.GetValue(op)?.ExtraMoveOperation;
    public static void SetExtraMoveOperation(this IOperationResult op, MoveResult operation) => PropertiesTable.GetOrCreateValue(op).ExtraMoveOperation = operation;
}
