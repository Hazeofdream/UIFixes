using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime.Injection;

namespace UIFixes;

public class OpenInteractions : BaseEmptyContextInteractions
{
    private readonly ItemContext _itemContext;

    public OpenInteractions(IntPtr pointer) : base(pointer) { }

    public OpenInteractions(ItemContext itemContext, ItemUiContext itemUiContext) : base(ClassInjector.DerivedConstructorPointer<OpenInteractions>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<BaseEmptyContextInteractions>(this, itemUiContext);

        _itemContext = itemContext;

        AddDynamicInteraction("UIFixesOpenAll", "All", new Action(OpenAll));
    }

    private void OpenAll()
    {
        if (_itemContext == null || _itemContext.Item is not CompoundItem)
        {
            return;
        }

        var taskSerializer = new TaskSerializer<ItemContext>(UIContext.gameObject);
        taskSerializer.Initialize(GetNestedContainers(_itemContext), containerContext =>
        {
            if (containerContext != null)
            {
                UIContext.OpenItem(containerContext.Item as CompoundItem, containerContext);
            }

            return Task.CompletedTask;
        });
    }

    public override bool HasIcons
    {
        get { return false; }
    }

    private static IEnumerable<ItemContext> GetNestedContainers(ItemContext first)
    {
        CompoundItem parent = first.Item as CompoundItem;

        yield return first;

        while (true)
        {
            var innerContainers = parent.GetFirstLevelItems()
                .Where(i => i != parent)
                .Where(i => i is CompoundItem innerContainer && innerContainer.Grids.Any());
            if (innerContainers.Count() != 1)
            {
                yield break;
            }

            var targetId = innerContainers.First().Id;
            var targetItemView = FindItemView(targetId);
            if (targetItemView == null)
            {
                yield return null; // Give the window another frame to open

                targetItemView = FindItemView(targetId);
                if (targetItemView == null)
                {
                    yield break;
                }
            }

            parent = targetItemView.Item as CompoundItem;
            yield return targetItemView.ItemContext;
        }
    }

    private static GridItemView FindItemView(string itemId)
    {
        return Singleton<PreloaderUI>.Instance.GetComponentsInChildren<GridItemView>()
            .FirstOrDefault(itemView => itemView.Item.Id == itemId);
    }
}
