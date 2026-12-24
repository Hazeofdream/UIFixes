using System;
using EFT.InventoryLogic;
using EFT.UI;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UIFixes;

public class EmptySlotMenuTrigger(IntPtr pointer) : MonoBehaviour(pointer), IPointerClickHandler, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
{
    private ItemUiContext _itemUiContext;
    private Slot _slot;
    private ItemContext _parentContext;
    private bool _hovered = false;

    // The context of the last menu that was opened. Nothing tells when the game is done with it, only that it is by the next one
    private static EmptySlotContext MenuContext;

    public void Init(Slot slot, ItemContext parentContext, ItemUiContext itemUiContext)
    {
        _itemUiContext = itemUiContext;
        _slot = slot;
        _parentContext = parentContext;
    }

    public void Update()
    {
        if (!_hovered)
        {
            return;
        }

        if (Settings.LinkedSearchKeyBind.Value.IsDown())
        {
            using EmptySlotContext context = new(_slot, _parentContext, _itemUiContext);
            var interactions = _itemUiContext.GetItemContextInteractions(context);
            interactions.ExecuteInteraction(EItemInfoButton.LinkedSearch);

            // Call this explicitly since screen transition prevents it from firing normally
            OnPointerExit(null);
        }
    }

    public void OnDestroy()
    {
        this.LetGo();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            MenuContext?.Dispose();
            MenuContext = new(_slot, _parentContext, _itemUiContext);
            _itemUiContext.ShowContextMenu(MenuContext, eventData.position);
        }
    }

    public void OnPointerDown(PointerEventData eventData) { }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _hovered = false;
    }

    public void OnPointerUp(PointerEventData eventData) { }
}

public class EmptySlotContext : ItemContext
{
    private readonly Slot _slot;
    private readonly ItemUiContext _itemUiContext;
    private EmptySlotMenu _menu;
    private bool _disposed;

    public EmptySlotContext(IntPtr pointer) : base(pointer) { }

    public EmptySlotContext(Slot slot, ItemContext parentContext, ItemUiContext itemUiContext) : base(ClassInjector.DerivedConstructorPointer<EmptySlotContext>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<ItemContext>(this, parentContext.Item, parentContext.ViewType, parentContext);

        _slot = slot;
        _itemUiContext = itemUiContext;
    }

    public override ContextInteractions<EItemInfoButton> GetItemContextInteractions(Il2CppSystem.Action closeAction)
    {
        _menu?.LetGo();
        _menu = new EmptySlotMenu(_slot, Source, _itemUiContext, () =>
        {
            Dispose();
            closeAction?.Invoke();
        });

        return _menu;
    }

    public override ItemContext CreateChild(Item item)
    {
        // Should never happen
        throw new NotImplementedException();
    }

    public override void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        base.Dispose();

        _menu?.LetGo();
        this.LetGo();
    }
}
