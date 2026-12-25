using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TeamCherry.Localization;
using TeamCherry.SharedUtils;
using UnityEngine;

namespace BellheartArena
{
    // Shown only on the Bellhart Wishwall; has no journal entry, delivery script, or vanilla wish counter.
    internal sealed class TrialWish : FullQuestBase
    {
        internal QuestType Kind;
        public override QuestType QuestType => Kind;
        public override bool IsAvailable => true;
        public override bool IsAccepted => false;
        public override bool IsHidden => false;
        public override bool HasBeenSeen { get; set; }
        public override bool CanComplete => PlayerData.instance.geo >= 1;
        protected override void OnEnable() { }
        protected override void OnDisable() { }
        public override string GetDescription(ReadSource source) =>
            "Offer a single Rosary to summon echoes of foes past in the toll of the bell.\n\n" +
            "While resting at or standing by the Bellhart bench, press F8 (or L3 + R3 on controller) to enter the Arena.\n\n" +
            "— GPT-6.3 Astra";
    }

    internal sealed partial class Arena
    {
        const string WishKey = Id + ".unlocked";
        TrialWish wish;
        float welcomeUntil;

        static bool Unlocked(SceneData scene) => scene.PersistentBools.GetValueOrDefault(Home, WishKey);
        static void Unlock(SceneData scene) => scene.PersistentBools.SetValue(new PersistentItemData<bool>
        {
            SceneName = Home,
            ID = WishKey,
            Value = true
        });

        // Reuse a donation wish's rosary icon, counter, and confirmation dialog; custom bell icon matches its world bounds.
        TrialWish CreateWish()
        {
            var donation = QuestManager.GetAllQuests().OfType<FullQuestBase>()
                .First(q => q.IsDonateType && q.Targets.Any(t => t.Counter is QuestTargetCurrency c && c.CurrencyType == CurrencyType.Money));
            var money = donation.Targets.Select(t => t.Counter).OfType<QuestTargetCurrency>().First(c => c.CurrencyType == CurrencyType.Money);
            var image = Texture("wish");
            var icon = Sprite.Create(image, new Rect(0, 0, image.width, image.height), Vector2.one * .5f,
                image.height / donation.QuestType.Icon.bounds.size.y, 0, SpriteMeshType.FullRect);
            icon.hideFlags = HideFlags.HideAndDontSave;
            var item = ScriptableObject.CreateInstance<TrialWish>();
            item.hideFlags = HideFlags.HideAndDontSave;
            item.name = WishKey;
            item.Kind = QuestType.Create(new LocalisedString(Id, "Type"), icon, Gold, icon, icon);
            item.Kind.hideFlags = HideFlags.HideAndDontSave;
            AccessTools.Field(typeof(QuestType), "isDonateType").SetValue(item.Kind, true);
            AccessTools.Field(typeof(BasicQuestBase), "displayName").SetValue(item, new LocalisedString(Id, "Title"));
            AccessTools.Field(typeof(FullQuestBase), "targets").SetValue(item, new[] {
                new FullQuestBase.QuestTarget { Counter = money, Count = 1, AltTest = new PlayerDataTest() }
            });
            AccessTools.Field(typeof(FullQuestBase), "descCounterType").SetValue(item, FullQuestBase.DescCounterTypes.None);
            AccessTools.Field(typeof(FullQuestBase), "listCounterType").SetValue(item, FullQuestBase.ListCounterTypes.None);
            AccessTools.Field(typeof(FullQuestBase), "rewardIconType").SetValue(item, FullQuestBase.IconTypes.None);
            // Optional values normally deserialized by Unity must be initialized manually on runtime-created wishes.
            foreach (string field in new[] { "overrideFontSize", "overrideParagraphSpacing", "overrideParagraphSpacingShort" })
                AccessTools.Field(typeof(FullQuestBase), field).SetValue(item, new OverrideFloat());
            return item;
        }

        // Append after vanilla filtering and caching so original quest ordering and visibility stay intact.
        static void OfferWish(QuestBoardInteractable __instance, FullQuestBase ___donateQuest, ref IReadOnlyCollection<QuestGroupBase> __result)
        {
            if (__instance.gameObject.scene.name != Home || Unlocked(GM.sceneData) || ___donateQuest is TrialWish) return;
            var sheets = (Dictionary<string, Dictionary<string, string>>)AccessTools.Field(typeof(TeamCherry.Localization.Language), "_currentEntrySheets").GetValue(null);
            if (!sheets.ContainsKey(Id)) sheets[Id] = new Dictionary<string, string> { ["Title"] = "Pact of Echoes", ["Type"] = "Trial" };
            if (!self.wish) self.wish = self.CreateWish();
            var list = __result.ToList();
            list.Add(self.wish);
            __result = list;
        }

        // Vanilla Wishwall supports at most 3 rows; when a 7th item appears, compress all 4 rows so selection never overlaps footer prompts.
        static void FitWish(List<InventoryItemGrid.GridSection> newCollections)
        {
            if (newCollections.Count != 1) return;
            var items = newCollections[0].Items;
            if (items.Count != 7 || !(items[6] is InventoryItemQuest last) || !(last.Quest is TrialWish)) return;
            float top = items[0].transform.localPosition.y;
            foreach (var item in items)
            {
                var pos = item.transform.localPosition;
                pos.y = Mathf.Lerp(top, pos.y, .80f);
                item.transform.localPosition = pos;
            }
        }

        // Vanilla settles the donation after confirming and closing the board. Intercept our wish so vanilla restores interaction normally.
        static void SettleWish(ref FullQuestBase ___donateQuest, QuestItemBoard ___questBoard)
        {
            if (!(___donateQuest is TrialWish item)) return;
            ___donateQuest = null;
            ___questBoard.HideCurrencyCounters(item);
            if (!item.CanComplete || Unlocked(GM.sceneData)) return;
            // Deduct this fee directly; infinite-rosary mods may bypass the generic TakeGeo handler.
            CurrencyCounter.RefreshStartCount(CurrencyType.Money);
            GM.playerData.geo--;
            Unlock(GM.sceneData);
            GM.QueueSaveGame();
            GM.DoQueuedSaveGame();
            CurrencyCounter.Take(1, CurrencyType.Money);
            ___questBoard.UpdateList();
            self.welcomeUntil = Time.realtimeSinceStartup + 7f;
        }

        static void InstallWish(Harmony h)
        {
            Patch(h, AccessTools.Method(typeof(QuestBoardInteractable), "GetDisplayedQuests"),
                postfix: new HarmonyMethod(typeof(Arena), nameof(OfferWish)));
            Patch(h, AccessTools.Method(typeof(QuestBoardInteractable), "OnEndDialogue"),
                prefix: new HarmonyMethod(typeof(Arena), nameof(SettleWish)));
            Patch(h, AccessTools.Method(typeof(InventoryItemGrid), "Setup", new[] { typeof(List<InventoryItemGrid.GridSection>) }),
                postfix: new HarmonyMethod(typeof(Arena), nameof(FitWish)));
        }
    }
}
