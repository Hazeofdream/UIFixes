using System;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.Injection;

namespace UIFixes;

public class MultiSelectItemContext : DragItemContext
{
    private readonly Il2CppSystem.Action _onParentDispose;
    private bool _disposed;

    public MultiSelectItemContext(IntPtr pointer) : base(pointer) { }

    public MultiSelectItemContext(ItemContext itemContext, ItemRotation rotation) : base(ClassInjector.DerivedConstructorPointer<MultiSelectItemContext>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<DragItemContext>(this, itemContext, rotation);

        // Adjust event handlers
        if (Source != null)
        {
            // Listen for underlying context being disposed, it might mean the item is gone (merged, destroyed, etc)
            _onParentDispose = this.WeakAction(static self => self.OnParentDispose());
            Source.add_OnDisposed(_onParentDispose);
            // This serves no purpose and causes stack overflows
            foreach (var handler in Source.OnCloseDependentWindowField.GetInvocationList())
            {
                if (handler.Target == this)
                {
                    Source.remove_OnCloseDependentWindow(handler.Cast<Il2CppSystem.Action>());
                }
            }
        }
    }

    public MultiSelectItemContext Refresh()
    {
        return Item == Source.Item ? new MultiSelectItemContext(Source, ItemRotation) : null;
    }

    public void UpdateDragContext(DragItemContext itemContext)
    {
        SetPosition(itemContext.CursorPosition, itemContext.ItemPosition);
        ItemRotation = itemContext.ItemRotation;
    }

    public override void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        base.Dispose();
        if (Source != null)
        {
            Source.remove_OnDisposed(_onParentDispose);
        }

        this.LetGo();
    }

    private void OnParentDispose()
    {
        if (Item.CurrentAddress == null ||
            (Item.CurrentAddress.Container.ParentItem is Magazine &&
            Item.CurrentAddress.Container.ParentItem is not CylinderMagazine))
        {
            // This item was entirely merged away, or went into a magazine
            MultiSelect.Deselect(this);
        }
    }

    // used by ItemUiContext.QuickFindAppropriatePlace, the one that picks a container, i.e. ctrl-click
    // DragItemContext (drag) defaults to None, but we want what the underlying item allows
    public override bool CanQuickMoveTo(ETargetContainer targetContainer)
    {
        return Source != null
            ? Source.CanQuickMoveTo(targetContainer)
            : base.CanQuickMoveTo(targetContainer);
    }
}
