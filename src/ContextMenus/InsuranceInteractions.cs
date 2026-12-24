using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Insurance;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Il2Cpp;

namespace UIFixes;

// Every entry is a dynamic interaction. A menu over an enum of our own would be a new generic type, which IL2CPP can't make
public class InsuranceInteractions : BaseEmptyContextInteractions
{
    private const string InsurerIdPrefix = "UIFixesInsurerId:";

    private readonly InsuranceCompany _insurance;
    private readonly List<Item> _items;
    private readonly int _playerRubles;
    private readonly Dictionary<string, int> _prices = [];
    private List<InsuredItem> _insurableItems;

    public InsuranceInteractions(IntPtr pointer) : base(pointer) { }

    public InsuranceInteractions(Item item, ItemUiContext uiContext, int playerRubles) : this([item], uiContext, playerRubles) { }

    public InsuranceInteractions(IEnumerable<Item> items, ItemUiContext uiContext, int playerRubles) : base(ClassInjector.DerivedConstructorPointer<InsuranceInteractions>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<BaseEmptyContextInteractions>(this, uiContext);

        _insurance = uiContext.Session.InsuranceCompany;
        _items = [.. items];
        _playerRubles = playerRubles;
    }

    public void LoadAsync(Action callback)
    {
        if (!_insurance.Insurers.Any())
        {
            AddDynamicInteraction("UIFixesNoInsurers", "None", null, error: "No insurers?");
        }

        _insurableItems = _insurance.GetInsurableItems(_items).ToList();

        _insurance.GetInsurePriceAsync(_insurableItems.ToIl2CppList(), new Action<Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<InsuredItem>>(_ =>
        {
            foreach (var insurer in _insurance.Insurers)
            {
                string insurerId = insurer.Id;
                int price = _insurableItems.Select(i => _insurance.InsureSummary[insurerId][i]).Where(s => s.Loaded).Sum(s => s.Amount);
                _prices[insurerId] = price;

                string priceColor = price > _playerRubles ? "#FF0000" : "#ADB8BC";

                string text = string.Format("<b><color=#C6C4B2>{0}</color> <color={1}>({2} ₽)</color></b>", insurer.LocalizedName, priceColor, price);

                AddDynamicInteraction(MakeInteractionId(insurerId), text, new Action(() => Insure(insurerId)));
            }

            callback();
        }));
    }

    private void Insure(string insurerId)
    {
        _insurance.SelectedInsurerId = insurerId;
        _insurance.InsureItems(_insurableItems.ToIl2CppList(), new Action<IResult>(result => { }));
    }

    public IResult GetButtonInteraction(string interactionId)
    {
        string traderId = interactionId.Split(':')[1];
        if (_prices[traderId] > _playerRubles)
        {
            return new FailedResult("ragfair/Not enough money", 0);
        }

        return SuccessfulResult.New;
    }

    public override bool HasIcons
    {
        get { return false; }
    }

    private static string MakeInteractionId(string traderId)
    {
        return InsurerIdPrefix + traderId;
    }

    public static bool IsInsuranceInteractionId(string id)
    {
        return id.StartsWith(InsurerIdPrefix);
    }
}

public static class InsuranceExtensions
{
    public static bool IsInsuranceInteraction(this DynamicContextInteraction interaction)
    {
        return InsuranceInteractions.IsInsuranceInteractionId(interaction.Id);
    }

    // The items and everything in them that can still be insured
    public static IEnumerable<InsuredItem> GetInsurableItems(this InsuranceCompany insurance, IEnumerable<Item> items)
    {
        InsuredItem[] insuredItems = items.Select(InsuredItem.FindOrCreate).ToArray();
        return insuredItems.SelectMany(GetChildren)
            .Flatten(GetChildren)
            .Concat(insuredItems)
            .Where(i => insurance.ItemTypeAvailableForInsurance(i) && !insurance.InsuredItems.Contains(i));

        IEnumerable<InsuredItem> GetChildren(InsuredItem item) => insurance.GetItemChildren(item);
    }
}
