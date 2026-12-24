using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.Repairing;
using EFT.UI;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Il2Cpp;

namespace UIFixes;

// Every entry is a dynamic interaction. A menu over an enum of our own would be a new generic type, which IL2CPP can't make
public class RepairInteractions : BaseEmptyContextInteractions
{
    private const string RepairerIdPrefix = "UIFixesRepairerId:";

    private readonly RepairController _repairController;
    private readonly int _playerRubles;
    private readonly IEnumerable<IRepairStrategy> _repairStrategies;
    private readonly IEnumerable<IRepairer> _repairers;

    public RepairInteractions(IntPtr pointer) : base(pointer) { }

    public RepairInteractions(Item item, ItemUiContext uiContext, int playerRubles) : this([item], uiContext, playerRubles) { }

    public RepairInteractions(IEnumerable<Item> items, ItemUiContext uiContext, int playerRubles) : base(ClassInjector.DerivedConstructorPointer<RepairInteractions>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<BaseEmptyContextInteractions>(this, uiContext);

        _repairController = uiContext.Session.RepairController;

        // Add empty action because otherwise it's null and it pukes on successful repair
        if (_repairController.OnSuccessfulRepairChangedEventField == null)
        {
            _repairController.add_OnSuccessfulRepairChangedEvent(new Action(() => { }));
        }

        _playerRubles = playerRubles;

        _repairStrategies = items.Where(IsRepairable).Select<Item, IRepairStrategy>(item => item.GetItemComponent<ArmorHolderComponent>() != null ?
            new ArmorRepairStrategy(item, _repairController) :
            new DefaultRepairStrategy(item, _repairController));

        _repairers = _repairStrategies.SelectMany(rs => rs.Repairers).DistinctBy(r => r.RepairerId);

        Load();
    }

    private void Load()
    {
        if (!_repairController.TraderRepairers.Any())
        {
            AddDynamicInteraction("UIFixesNoRepairers", "None", null, error: "No repairers?");
        }

        foreach (IRepairer repairer in _repairers)
        {
            double totalKitAmount = 0f;
            int totalPrice = 0;

            foreach (var repairStrategy in _repairStrategies)
            {
                repairStrategy.CurrentRepairer = repairer;

                if (!repairStrategy.CanRepair(repairStrategy.CurrentRepairer, repairStrategy.CurrentRepairer.Targets))
                {
                    continue;
                }

                float repairAmount = GetClampedRepairAmount(repairStrategy);
                if (repairAmount < float.Epsilon)
                {
                    continue;
                }
                else if (repairer is RepairKitsCollection repairKit)
                {
                    totalKitAmount += repairStrategy.GetRepairPrice(repairAmount, repairKit);
                }
                else
                {
                    totalPrice += repairStrategy.GetCurrencyPrice(repairAmount);
                }
            }

            string text;
            if (totalKitAmount > double.Epsilon)
            {
                var repairKit = repairer as RepairKitsCollection;
                float pointsLeft = repairKit.GetRepairPoints();

                string costColor = totalKitAmount > pointsLeft ? "#FF0000" : "#ADB8BC";
                text = string.Format("<b><color=#C6C4B2>{0}</color> <color={1}>({2} {3})</color></b>", repairer.LocalizedName, costColor, Math.Round(totalKitAmount, 2).ToString(CultureInfo.InvariantCulture), "RP".Localized());
            }
            else if (totalPrice > 0)
            {
                string priceColor = totalPrice > _playerRubles ? "#FF0000" : "#ADB8BC";
                text = string.Format("<b><color=#C6C4B2>{0}</color> <color={1}>({2} ₽)</color></b>", repairer.LocalizedName, priceColor, totalPrice);
            }
            else
            {
                text = string.Format("<b><color=#C6C4B2>{0}</color></b>", repairer.LocalizedName);
            }

            // BSG using display strings for keys again...
            // Multiple repair kit types with the same short name will result in dupes that throw exceptions.
            string dedupedText = text;
            int dupeCount = 1;
            while (_dynamicInteractions.ContainsKey(dedupedText))
            {
                dupeCount++;
                dedupedText = text + string.Format("<b><color=#C6C4B2> #{0}</color></b>", dupeCount);
            }

            string repairerId = repairer.RepairerId;
            AddDynamicInteraction(MakeInteractionId(repairerId), dedupedText, new Action(() => Repair(repairerId)));
        }
    }

    private static bool IsRepairable(Item item)
    {
        return item.GetItemComponent<RepairableComponent>() != null ||
            (item.GetItemComponent<ArmorHolderComponent>()?.ArmorPlates.Any() ?? false);
    }

    private static float GetClampedRepairAmount(IRepairStrategy repairStrategy)
    {
        float repairAmount = repairStrategy.HowMuchRepairScoresCanAccept();

        // The repair window round-trips this amount through a UI element that operatoes on percents, so it divides this by the max durability
        // The UI element however has a minimum value of 0.001, which artificially caps how small a repair can be. To emulate this I have to do the same math
        float percentAmount = repairAmount / repairStrategy.TemplateDurability();

        return percentAmount < 0.001f ? 0 : repairAmount;
    }

    private async void Repair(string repairerId)
    {
        bool anySuccess = false;
        foreach (var repairStrategy in _repairStrategies)
        {
            var repairer = repairStrategy.Repairers.FirstOrDefault(r => r.RepairerId == repairerId);
            if (repairer == null)
            {
                continue;
            }

            repairStrategy.CurrentRepairer = repairer;
            IResult result = await repairStrategy.RepairItem(repairStrategy.HowMuchRepairScoresCanAccept(), null).AsManaged();
            if (result.Succeed)
            {
                anySuccess = true;
                NotificationManager.DisplayMessageNotification(string.Format("{0} {1:F1}", "Item successfully repaired to".Localized(null), repairStrategy.Durability()), ENotificationDurationType.Default, ENotificationIconType.Default, null);
            }
        }

        if (anySuccess)
        {
            Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.RepairComplete);
        }
    }

    public IResult GetButtonInteraction(string interactionId)
    {
        string repairerId = interactionId.Split(':')[1];
        IRepairer repairer = _repairers.Single(r => r.RepairerId == repairerId);

        if (!_repairStrategies.Any(rs => rs.CanRepair(repairer, repairer.Targets)))
        {
            return new FailedResult(ERepairStatusWarning.ExceptionRepairItem.ToString());
        }

        double totalKitAmount = 0f;
        int totalPrice = 0;

        var repairKit = repairer as RepairKitsCollection;

        foreach (var repairStrategy in _repairStrategies)
        {
            repairStrategy.CurrentRepairer = repairer;

            float repairAmount = GetClampedRepairAmount(repairStrategy);
            if (repairAmount < float.Epsilon || !repairStrategy.CanRepair(repairStrategy.CurrentRepairer, repairStrategy.CurrentRepairer.Targets))
            {
                continue;
            }
            else if (repairKit != null)
            {
                totalKitAmount += repairStrategy.GetRepairPrice(repairAmount, repairKit);
            }
            else
            {
                totalPrice += repairStrategy.GetCurrencyPrice(repairAmount);
            }
        }

        if (totalKitAmount > double.Epsilon && repairKit != null)
        {
            // This check is only for repair kits
            if (_repairStrategies.Any(rs => rs.IsNoCorrespondingArea()))
            {
                return new FailedResult(ERepairStatusWarning.NoCorrespondingArea.ToString());
            }

            float pointsLeft = repairKit.GetRepairPoints();
            if (totalKitAmount > pointsLeft)
            {
                return new FailedResult(ERepairStatusWarning.NotEnoughRepairPoints.ToString());
            }
        }
        else if (totalPrice > 0)
        {
            if (totalPrice > _playerRubles)
            {
                return new FailedResult(ERepairStatusWarning.NotEnoughMoney.ToString());
            }
        }
        else
        {
            return new FailedResult(ERepairStatusWarning.NothingToRepair.ToString());
        }

        // BrokenItemError is not actually an error, they just implemented it that way - it shows a bunch of red text but it doesn't prevent repair
        // Leaving this here to remember
        // if (repairStrategy.BrokenItemError())
        // {
        //     return new FailedResult(ERepairStatusWarning.BrokenItem.ToString());
        // }

        return SuccessfulResult.New;
    }

    public override bool HasIcons
    {
        get { return false; }
    }

    private static string MakeInteractionId(string traderId)
    {
        return RepairerIdPrefix + traderId;
    }

    public static bool IsRepairInteractionId(string id)
    {
        return id.StartsWith(RepairerIdPrefix);
    }
}

public static class RepairExtensions
{
    public static bool IsRepairInteraction(this DynamicContextInteraction interaction)
    {
        return RepairInteractions.IsRepairInteractionId(interaction.Id);
    }
}