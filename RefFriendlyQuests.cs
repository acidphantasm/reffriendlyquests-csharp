using System.Reflection;
using System.Text.Json.Serialization;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace RefFriendlyQuests;

public record QuestConditionsFile
{
    [JsonPropertyName("AvailableForFinish")]
    public List<QuestCondition>? AvailableForFinish { get; init; }
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 14)]
public class RefFriendlyQuests(
    TemplateTable templateTable,
    LocaleTable localeTable,
    TradersTable tradersTable,
    ModHelper modHelper,
    ItemHelper itemHelper,
    RefFriendlyModConfig config)
    : IOnLoad
{
    private Dictionary<MongoId, QuestConditionTypes> _fixedQuestData = null!;
    private readonly Dictionary<MongoId, List<string>> _originalConditionIds = new();
    private readonly List<MongoId> _refQuests =
    [
        "6834158f2f0e2a7eb90b62c8", // easy money p2
        "675c15fbf7da9792a4059871", // provide viewership
        "68341846186efa3c5b07f989", // balancing p1
        "68341a0b2f0e2a7eb90b62d4", // balancing p2
        "68341b407559f4e6d50bc0ce", // surprise
        "68341c4babec72d95d0c1260", // create a distraction p1
        "68341d7d7559f4e6d50bc0db", // create a distraction p2
        "68341eb25619c8e2a9031501", // to great heights p1 - arena -> 10 pmc
        "68341f6fe2e7ef70a3060a0a", // to great heights p2 - arena -> 15 pmc
        "6834202a186efa3c5b07f9a2", // to great heights p3 - arena -> 20 pmc
        "683421515619c8e2a9031511", // to great heights p4 - arena -> 25 pmc
        "68342265a8d674b5740b31f0", // to great heights p5 - arena -> 50 pmc
        "697895277d31587eab080266", // to great heights p6 (1.3.5.1) - arena -> 60 pmc
        "69788d4e963f08d9140bce19", // professional fitness p1 (1.3.5.1) - arena -> 5 pmc
        "6978907718bd6d7cbd0e8b8e", // professional fitness p2 (1.3.5.1) - already 20 pmc
        "69789660b2187365e70bb94a", // hold the lead (1.3.5.1) - already 75 pmc
        "6834233fecd5cf3a440d855b", // against the conscience p1
        "68342446a8d674b5740b31fc", // against the conscience p2 - arena -> 10 any with each weapon type
        "6834254f2f0e2a7eb90b62ef"  // decisions
    ];

    private readonly List<MongoId> _refQuestsToEdit =
    [
        "68341eb25619c8e2a9031501", // to great heights p1 - arena -> 10 pmc
        "68341f6fe2e7ef70a3060a0a", // to great heights p2 - arena -> 15 pmc
        "6834202a186efa3c5b07f9a2", // to great heights p3 - arena -> 20 pmc
        "683421515619c8e2a9031511", // to great heights p4 - arena -> 25 pmc
        "68342265a8d674b5740b31f0", // to great heights p5 - arena -> 50 pmc
        "697895277d31587eab080266", // to great heights p6 (1.3.5.1) - arena -> 60 pmc
        "69788d4e963f08d9140bce19", // professional fitness p1 (1.3.5.1) - arena -> 5 pmc
        "68342446a8d674b5740b31fc", // against the conscience p2 - arena -> 10 any with each weapon type
    ];

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        _fixedQuestData = modHelper.GetJsonDataFromFile<Dictionary<MongoId, QuestConditionTypes>>(pathToMod, "db/quests.json");

        AddWeaponsToQuestsIfMissing();
        EditQuests();
        FixLocales();
        if (config.ChangeLoyaltyLevelRequirements) ChangeLoyalty();
        if (config.AddLegaMedalRewards) AddLegaMedalRewards();
        MultiplyGpCoin();

        return Task.CompletedTask;
    }

    private void AddWeaponsToQuestsIfMissing()
    {
        if (!_fixedQuestData.TryGetValue("68342446a8d674b5740b31fc", out var questData) || questData.AvailableForFinish is null)
            return;

        var items = templateTable.Items;
        foreach (var item in items)
        {
            if (itemHelper.IsOfBaseclass(item.Key, BaseClasses.ASSAULT_CARBINE))
            {
                questData.AvailableForFinish.ElementAtOrDefault(0)?.Counter?.Conditions?.FirstOrDefault()?.Weapon?.Add(item.Key);
                continue;
            }
            if (itemHelper.IsOfBaseclass(item.Key, BaseClasses.ASSAULT_RIFLE))
            {
                questData.AvailableForFinish.ElementAtOrDefault(1)?.Counter?.Conditions?.FirstOrDefault()?.Weapon?.Add(item.Key);
                continue;
            }
            if (itemHelper.IsOfBaseclass(item.Key, BaseClasses.MACHINE_GUN))
            {
                questData.AvailableForFinish.ElementAtOrDefault(2)?.Counter?.Conditions?.FirstOrDefault()?.Weapon?.Add(item.Key);
                continue;
            }
            if (itemHelper.IsOfBaseclass(item.Key, BaseClasses.MARKSMAN_RIFLE))
            {
                questData.AvailableForFinish.ElementAtOrDefault(3)?.Counter?.Conditions?.FirstOrDefault()?.Weapon?.Add(item.Key);
                continue;
            }
            if (itemHelper.IsOfBaseclass(item.Key, BaseClasses.SHOTGUN))
            {
                questData.AvailableForFinish.ElementAtOrDefault(4)?.Counter?.Conditions?.FirstOrDefault()?.Weapon?.Add(item.Key);
                continue;
            }
            if (itemHelper.IsOfBaseclass(item.Key, BaseClasses.SMG))
            {
                questData.AvailableForFinish.ElementAtOrDefault(5)?.Counter?.Conditions?.FirstOrDefault()?.Weapon?.Add(item.Key);
            }
        }
    }

    private void EditQuests()
    {
        var quests = templateTable.Quests;

        foreach (var quest in _refQuests)
        {
            if (quests.TryGetValue(quest, out var questTemplate) &&
                questTemplate.Conditions.AvailableForFinish is { } conditions)
            {
                var ids = new List<string>();
                foreach (var cond in conditions)
                {
                    if (!string.IsNullOrEmpty(cond.Id)) ids.Add(cond.Id);
                    if (!string.IsNullOrEmpty(cond.Counter?.Id)) ids.Add(cond.Counter.Id);
                    if (cond.Counter?.Conditions is { } subConditions)
                    {
                        foreach (var sub in subConditions)
                        {
                            if (!string.IsNullOrEmpty(sub.Id)) ids.Add(sub.Id);
                        }
                    }
                }
                _originalConditionIds[quest] = ids;
            }
        }

        foreach (var quest in _refQuestsToEdit)
        {
            if (quests.TryGetValue(quest, out var questTemplate) && _fixedQuestData.TryGetValue(quest, out var fixedData))
            {
                questTemplate.Conditions.AvailableForFinish = fixedData.AvailableForFinish;
            }
        }

        UpdateQuestLocalization(quests, "697895277d31587eab080266", "6978a2bc18130b67d9156d7a", "Eliminate 60 PMCs");
        UpdateQuestLocalization(quests, "69788d4e963f08d9140bce19", "69788d4e963f08d9140bce1c", "Eliminate 5 PMCs");
        UpdateQuestLocalization(quests, "6978907718bd6d7cbd0e8b8e", "6978907718bd6d7cbd0e8b91", "Eliminate 20 PMCs");
        UpdateQuestLocalization(quests, "69789660b2187365e70bb94a", "69789660b2187365e70bb94d", "Eliminate 75 PMCs");
    }

    private static void UpdateQuestLocalization(Dictionary<MongoId, Quest> quests, MongoId questId, string condId, string text)
    {
        if (!quests.TryGetValue(questId, out var questTemplate) || questTemplate.Localization is null)
            return;

        foreach (var (_, langDict) in questTemplate.Localization)
        {
            if (langDict is not null)
                langDict[condId] = text;
        }
    }

    private void FixLocales()
    {
        var globalLocale = localeTable.Global;
        foreach (var (_, lazyLoadedLocales) in globalLocale)
        {
            lazyLoadedLocales.AddTransformer(localeData =>
            {
            if (localeData is not null)
            {
                localeData[_fixedQuestData["68341eb25619c8e2a9031501"].AvailableForFinish?[0].Id!] = "Eliminate 10 PMCs";
                localeData[_fixedQuestData["68341f6fe2e7ef70a3060a0a"].AvailableForFinish?[0].Id!] = "Eliminate 15 PMCs";
                localeData[_fixedQuestData["6834202a186efa3c5b07f9a2"].AvailableForFinish?[0].Id!] = "Eliminate 20 PMCs";
                localeData[_fixedQuestData["683421515619c8e2a9031511"].AvailableForFinish?[0].Id!] = "Eliminate 25 PMCs";
                localeData[_fixedQuestData["68342265a8d674b5740b31f0"].AvailableForFinish?[0].Id!] = "Eliminate 50 PMCs";
                SetQuestLocale(localeData, "697895277d31587eab080266", _fixedQuestData["697895277d31587eab080266"].AvailableForFinish?[0].Id, "Eliminate 60 PMCs");
                SetQuestLocale(localeData, "69788d4e963f08d9140bce19", _fixedQuestData["69788d4e963f08d9140bce19"].AvailableForFinish?[0].Id, "Eliminate 5 PMCs");
                SetQuestLocale(localeData, "6978907718bd6d7cbd0e8b8e", null, "Eliminate 20 PMCs");
                SetQuestLocale(localeData, "69789660b2187365e70bb94a", null, "Eliminate 75 PMCs");
                localeData[_fixedQuestData["68342446a8d674b5740b31fc"].AvailableForFinish?[0].Id!] = "Eliminate any 10 targets with Assault Carbines";
                localeData[_fixedQuestData["68342446a8d674b5740b31fc"].AvailableForFinish?[1].Id!] = "Eliminate any 10 targets with Assault Rifles";
                localeData[_fixedQuestData["68342446a8d674b5740b31fc"].AvailableForFinish?[2].Id!] = "Eliminate any 10 targets with LMGs";
                localeData[_fixedQuestData["68342446a8d674b5740b31fc"].AvailableForFinish?[3].Id!] = "Eliminate any 10 targets with Marksman Rifles";
                localeData[_fixedQuestData["68342446a8d674b5740b31fc"].AvailableForFinish?[4].Id!] = "Eliminate any 10 targets with Shotguns";
                localeData[_fixedQuestData["68342446a8d674b5740b31fc"].AvailableForFinish?[5].Id!] = "Eliminate any 10 targets with SMGs";
            }
                return localeData;
            }   
        );
    }
}
    private void SetQuestLocale(Dictionary<string, string> localeData, MongoId questId, string? newCondId, string text)
    {
        if (!string.IsNullOrEmpty(newCondId))
        {
            localeData[newCondId] = text;
            localeData[$"{questId} {newCondId}"] = text;
        }
        if (_originalConditionIds.TryGetValue(questId, out var origIds))
        {
            foreach (var id in origIds)
            {
                localeData[id] = text;
                localeData[$"{questId} {id}"] = text;
            }
        }
    }
    private void ChangeLoyalty()
    {
        var refBase = tradersTable.GetTrader(Traders.REF)?.Base;
        foreach (var loyaltyLevel in refBase?.LoyaltyLevels ?? [])
        {
            if (loyaltyLevel.MinStanding == 0)
                continue;
            loyaltyLevel.MinStanding = Math.Round(loyaltyLevel.MinStanding * config.LoyaltyLevelMultiplier, 2);
        }
    }
    private void AddLegaMedalRewards()
    {
        var quests = templateTable.Quests;
        foreach (var quest in _refQuests)
        {
            if (!quests.TryGetValue(quest, out var questTemplate) ||
            questTemplate.Rewards is null ||
            !questTemplate.Rewards.TryGetValue("Success", out var successRewards))
            {
                continue;
            }
            var alreadyHasLega = false;
            foreach (var reward in successRewards)
            {
                if (reward.Items is not null && reward.Items.Count > 0)
                {
                    if (reward.Items[0].Template == ItemTpl.BARTER_LEGA_MEDAL)
                    {
                        alreadyHasLega = true;
                        break;
                    }
                }
            }
            if (!alreadyHasLega)
            {
                successRewards.Add(new Reward()
                {
                    AvailableInGameEditions = [],
                    FindInRaid = false,
                    GameMode = [
                "regular",
"pve"
                ],
                    Id = "68341d7d7559f4e6d50bc0e7",
                    IsEncoded = false,
                    IsHidden = false,
                    Items =
                [
                new()
{
Id = "68a9695194f6582e59140ee9",
Template = "6656560053eaaa7a23349c86",
Upd = new()
{
StackObjectsCount = 1
},
}
                ],
                    Target = "68a9695194f6582e59140ee9",
                    Type = RewardType.Item,
                    Unknown = false,
                    Value = 1
                });
            }
        }
    }
    private void MultiplyGpCoin()
    {
        var quests = templateTable.Quests;
        foreach (var quest in _refQuests)
        {
            if (!quests.TryGetValue(quest, out var questTemplate) ||
            questTemplate.Rewards is null ||
            !questTemplate.Rewards.TryGetValue("Success", out var successRewards))
            {
                continue;
            }
            var index = successRewards.FindIndex(0, x => x.Items is { Count: > 0 } && x.Items[0].Template == ItemTpl.MONEY_GP_COIN);
            if (index == -1)
                continue;
            var stackCount = successRewards[index].Items?[0].Upd?.StackObjectsCount;
            if (stackCount is null)
                continue;
            var newStackCount = Math.Round(stackCount.Value * config.GpCoinMultiplier);
            successRewards[index].Items![0].Upd = new Upd { StackObjectsCount = newStackCount };
            successRewards[index].Value = newStackCount;
        }
    }
}