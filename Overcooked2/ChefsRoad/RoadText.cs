using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>What one option card says: a title, one to three lines, and a footer (price, Heat...).</summary>
    internal sealed class RoadOptionText
    {
        public string Title = "";
        public string Body = "";
        public string Footer = "";
        /// <summary>Can't be taken now (too dear, nothing to plant...): the card is drawn faded.</summary>
        public bool Dim;
        /// <summary>A PreLevel toggle that is on.</summary>
        public bool Selected;
    }

    /// <summary>
    /// Every string the Road screens and HUD show, built on each machine from ids and numbers
    /// (nothing displayed is ever sent). Numbers in effect texts come from RoadTuning, so they stay
    /// right when the tuning changes.
    /// </summary>
    internal static class RoadText
    {
        internal static string N(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Pct(float share)
        {
            return N(Mathf.RoundToInt(share * 100f));
        }

        private static string Factor(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string Signed(int value)
        {
            return value > 0 ? "+" + N(value) : N(value);
        }

        // ---- names ------------------------------------------------------------------------------

        internal static string NodeName(NodeType type)
        {
            switch (type)
            {
                case NodeType.Kitchen: return Lang.T("Kitchen", "Bếp");
                case NodeType.Elite: return Lang.T("Elite", "Bếp tinh anh");
                case NodeType.Market: return Lang.T("Market", "Chợ");
                case NodeType.Event: return Lang.T("Event", "Sự kiện");
                case NodeType.Rest: return Lang.T("Rest", "Nghỉ chân");
                case NodeType.Boss: return Lang.T("Boss", "Trùm");
                default: return "?";
            }
        }

        internal static string NodeInfo(NodeType type)
        {
            switch (type)
            {
                case NodeType.Kitchen: return Lang.T("One level with a twist. Coins, sometimes a seed.", "Một màn có biến cố. Được xu, đôi khi có hạt giống.");
                case NodeType.Elite: return Lang.T("Hotter, with two twists. Double coins and a relic.", "Nóng hơn, có hai biến cố. Xu gấp đôi và một bảo vật.");
                case NodeType.Market: return Lang.T("Shop, farm and kitchen upgrades. No level.", "Cửa hàng, nông trại và nâng cấp bếp. Không có màn chơi.");
                case NodeType.Event: return Lang.T("A story with a choice to make.", "Một câu chuyện và một lựa chọn.");
                case NodeType.Rest: return Lang.T("Get back Reputation, or plant a free seed.", "Hồi Danh tiếng, hoặc gieo một hạt giống miễn phí.");
                case NodeType.Boss: return Lang.T("The chapter's last kitchen, with a rule of its own.", "Bếp cuối chương, có luật riêng.");
                default: return "";
            }
        }

        internal static string TwistName(int twist)
        {
            switch ((Twist)twist)
            {
                case Twist.RushHour: return Lang.T("Rush hour", "Giờ cao điểm");
                case Twist.ShortFuse: return Lang.T("Short fuse", "Ngòi ngắn");
                case Twist.CrowdedBoard: return Lang.T("Crowded board", "Bảng đơn chật");
                case Twist.SlowDishes: return Lang.T("Slow dishes", "Đĩa về chậm");
                case Twist.HotPans: return Lang.T("Hot pans", "Chảo nóng");
                case Twist.SilentPass: return Lang.T("Silent pass", "Không tiền boa");
                case Twist.HarshCritic: return Lang.T("Harsh critic", "Khách khó tính");
                case Twist.NoSecondPlates: return Lang.T("No second plates", "Cấm giao sai");
                case Twist.DullKnives: return Lang.T("Dull knives", "Dao cùn");
                case Twist.TiredLegs: return Lang.T("Tired legs", "Chân mỏi");
                case Twist.SplitDuties: return Lang.T("Split duties", "Chia việc");
                case Twist.OneTrick: return Lang.T("One-trick", "Một chiêu");
                case Twist.BlindTickets: return Lang.T("Blind tickets", "Phiếu mù");
                case Twist.GreaseFire: return Lang.T("Grease fire", "Cháy dầu");
                case Twist.ShortStock: return Lang.T("Short stock", "Thiếu hàng");
                default: return "?";
            }
        }

        internal static string TwistEffect(int twist)
        {
            switch ((Twist)twist)
            {
                case Twist.RushHour:
                    return Lang.F("Orders come {0}% sooner.", "Đơn đến sớm hơn {0}%.", Pct(1f - RoadTuning.RushHourGap));
                case Twist.ShortFuse:
                    return Lang.F("Orders run out {0}% sooner.", "Đơn hết hạn sớm hơn {0}%.", Pct(1f - RoadTuning.ShortFuseLifetime));
                case Twist.CrowdedBoard:
                    return Lang.F("+{0} open order.", "+{0} đơn mở cùng lúc.", N(RoadTuning.CrowdedBoardOrders));
                case Twist.SlowDishes:
                    return Lang.F("Plates come back {0}% slower.", "Đĩa bẩn trả về chậm hơn {0}%.", Pct(RoadTuning.SlowDishesReturn - 1f));
                case Twist.HotPans:
                    return Lang.F("Cooked food burns {0}% sooner.", "Đồ chín cháy sớm hơn {0}%.", Pct(1f - RoadTuning.HotPansBurnTime));
                case Twist.SilentPass:
                    return Lang.F("No tips, only base score. Target x{0}.", "Không có tiền boa, chỉ tính điểm gốc. Mục tiêu x{0}.", Factor(RoadTuning.SilentPassTarget));
                case Twist.HarshCritic:
                    return Lang.F("An expired order costs x{0}.", "Đơn hết hạn bị trừ x{0}.", Factor(RoadTuning.HarshCriticExpiry));
                case Twist.NoSecondPlates:
                    return Lang.F("A wrong dish costs {0} points.", "Giao sai món bị trừ {0} điểm.", N(RoadTuning.WrongDishPoints));
                case Twist.DullKnives:
                    return Lang.F("Both chefs chop {0}% slower.", "Cả hai đầu bếp thái chậm hơn {0}%.", Pct(1f - RoadTuning.DullKnivesChop));
                case Twist.TiredLegs:
                    return Lang.F("Both chefs move {0}% slower.", "Cả hai đầu bếp đi chậm hơn {0}%.", Pct(1f - RoadTuning.TiredLegsMove));
                case Twist.SplitDuties:
                    return Lang.T("Chef 1 can't use sinks; chef 2 can't use the pass.", "Đầu bếp 1 không dùng được bồn rửa; đầu bếp 2 không dùng được quầy giao.");
                case Twist.OneTrick:
                    return Lang.T("Each chef can use only one of their actives.", "Mỗi đầu bếp chỉ dùng được một kỹ năng chủ động.");
                case Twist.BlindTickets:
                    return Lang.F("An order's recipe stays hidden until its last {0} s.", "Công thức của đơn bị ẩn tới {0} giây cuối.", N(Mathf.RoundToInt(RoadTuning.BlindTicketsReveal)));
                case Twist.GreaseFire:
                    return Lang.F("A random stove catches fire every {0}-{1} s.", "Một bếp ngẫu nhiên bốc cháy mỗi {0}-{1} giây.",
                        N(Mathf.RoundToInt(RoadTuning.GreaseFireMin)), N(Mathf.RoundToInt(RoadTuning.GreaseFireMax)));
                case Twist.ShortStock:
                    return Lang.T("Crates hold a limited number of items.", "Thùng nguyên liệu chỉ có số lượng giới hạn.");
                default: return "";
            }
        }

        /// <summary>Twist names joined ("Rush hour, Hot pans"); empty for none.</summary>
        internal static string TwistList(IList<int> twists)
        {
            if (twists == null || twists.Count == 0) return "";
            var text = new StringBuilder();
            for (int i = 0; i < twists.Count; i++)
            {
                if (twists[i] <= 0) continue;
                if (text.Length > 0) text.Append(", ");
                text.Append(TwistName(twists[i]));
            }
            return text.ToString();
        }

        /// <summary>For one-line strips: the names while they fit, else just how many ("6 twists").</summary>
        internal static string TwistSummary(IList<int> twists)
        {
            if (twists == null || twists.Count <= 4) return TwistList(twists);
            return Lang.F("{0} twists", "{0} biến cố", N(twists.Count));
        }

        internal static string BossName(int boss)
        {
            switch ((Boss)boss)
            {
                case Boss.Rush: return Lang.T("The Rush", "Cơn Lốc");
                case Boss.Inferno: return Lang.T("The Inferno", "Lò Lửa");
                case Boss.BlindCritic: return Lang.T("The Blind Critic", "Nhà Phê Bình Mù");
                case Boss.Famine: return Lang.T("The Famine", "Nạn Đói");
                case Boss.Split: return Lang.T("The Split", "Chia Đôi");
                case Boss.Gauntlet: return Lang.T("The Gauntlet", "Thử Thách Cuối");
                default: return "";
            }
        }

        internal static string BossRule(int boss)
        {
            switch ((Boss)boss)
            {
                case Boss.Rush:
                    return Lang.F("Orders speed up every {0} s (x{1} each time).", "Cứ {0} giây đơn lại đến nhanh hơn (x{1} mỗi lần).",
                        N(Mathf.RoundToInt(RoadTuning.RushEvery)), Factor(RoadTuning.RushFactor));
                case Boss.Inferno:
                    return Lang.F("A grease fire every {0} s. A fire left burning {1} s costs {2} Reputation.",
                        "Cháy dầu mỗi {0} giây. Để lửa cháy {1} giây mất {2} Danh tiếng.",
                        N(Mathf.RoundToInt(RoadTuning.InfernoFireEvery)), N(Mathf.RoundToInt(RoadTuning.InfernoBurnLimit)), N(RoadTuning.InfernoRepLoss));
                case Boss.BlindCritic:
                    return Lang.F("One order in {0} is a critic's: x{1} score if served, -{2} Reputation if it expires.",
                        "Cứ {0} đơn có một đơn của giám khảo: giao được x{1} điểm, để hết hạn mất {2} Danh tiếng.",
                        N(RoadTuning.CriticEvery), Factor(RoadTuning.CriticScore), N(RoadTuning.CriticRepLoss));
                case Boss.Famine:
                    return Lang.F("Crates start almost empty. Each dish served adds {0} stock to a random crate.",
                        "Thùng nguyên liệu gần như trống. Mỗi món giao xong thêm {0} vào một thùng ngẫu nhiên.", N(RoadTuning.FamineRefill));
                case Boss.Split:
                    return Lang.F("Every {0} s the two chefs' duties swap.", "Cứ {0} giây hai đầu bếp lại đổi việc cho nhau.",
                        N(Mathf.RoundToInt(RoadTuning.SplitSwapEvery)));
                case Boss.Gauntlet:
                    return Lang.F("A new twist every {0} s, up to {1}. Reach {2}% of the target by halfway, or lose at once.",
                        "Mỗi {0} giây thêm một biến cố, tối đa {1}. Phải đạt {2}% mục tiêu khi hết nửa thời gian, nếu không thua ngay.",
                        N(Mathf.RoundToInt(RoadTuning.GauntletEvery)), N(RoadTuning.GauntletMaxTwists), Pct(RoadTuning.GauntletHalfway));
                default: return "";
            }
        }

        /// <summary>The HUD countdown to a boss's next event (RoadBosses.NextEventIn).</summary>
        internal static string BossTimer(int boss, int seconds)
        {
            switch ((Boss)boss)
            {
                case Boss.Rush: return Lang.F("Faster in {0} s", "Nhanh hơn sau {0} giây", N(seconds));
                case Boss.Inferno: return Lang.F("Next fire in {0} s", "Đám cháy tới sau {0} giây", N(seconds));
                case Boss.Split: return Lang.F("Duties swap in {0} s", "Đổi việc sau {0} giây", N(seconds));
                case Boss.Gauntlet: return Lang.F("New twist in {0} s", "Biến cố mới sau {0} giây", N(seconds));
                default: return Lang.F("Next in {0} s", "Lần tới sau {0} giây", N(seconds));
            }
        }

        internal static string CropName(int crop)
        {
            switch ((Crop)crop)
            {
                case Crop.Herbs: return Lang.T("Herbs", "Rau thơm");
                case Crop.Tomatoes: return Lang.T("Tomatoes", "Cà chua");
                case Crop.Rice: return Lang.T("Rice", "Lúa gạo");
                case Crop.Peppers: return Lang.T("Peppers", "Ớt");
                case Crop.Saffron: return Lang.T("Saffron", "Nghệ tây");
                case Crop.Mushrooms: return Lang.T("Mushrooms", "Nấm");
                case Crop.Truffle: return Lang.T("Truffle", "Nấm cục");
                case Crop.GoldenOnion: return Lang.T("Golden onion", "Hành vàng");
                default: return "?";
            }
        }

        internal static string CropUse(int crop)
        {
            switch ((Crop)crop)
            {
                case Crop.Herbs:
                    return Lang.F("Boost: +{0}% tips for one level.", "Tăng cường: +{0}% tiền boa trong một màn.", Pct(RoadTuning.HerbsTipBonus));
                case Crop.Tomatoes: return Lang.T("Premium tomato orders.", "Đơn cà chua cao cấp.");
                case Crop.Rice: return Lang.T("Premium rice orders.", "Đơn cơm cao cấp.");
                case Crop.Peppers:
                    return Lang.F("Boost: +{0} relic choice at the next Elite. Grows only at Heat {1}+.",
                        "Tăng cường: thêm {0} lựa chọn bảo vật ở bếp tinh anh kế tiếp. Chỉ lớn ở Độ nóng {1} trở lên.",
                        N(RoadTuning.PeppersRelicChoices), N(RoadTuning.GrowHeatMin));
                case Crop.Saffron:
                    return Lang.F("Premium orders x{0}. Sells high.", "Đơn cao cấp x{0}. Bán được giá.", Factor(RoadTuning.SaffronPremiumFactor));
                case Crop.Mushrooms:
                    return Lang.T("Boost: no Reputation loss next level. Grows only on lost levels.", "Tăng cường: màn kế tiếp không mất Danh tiếng. Chỉ lớn ở màn thua.");
                case Crop.Truffle:
                    return Lang.T("Pays for a recipe book of any tier, or sells for a lot.", "Đổi được sách công thức bậc bất kỳ, hoặc bán được nhiều xu.");
                case Crop.GoldenOnion:
                    return Lang.F("Raises the Reputation cap by 1 ({0} times at most).", "Tăng giới hạn Danh tiếng thêm 1 (tối đa {0} lần).", N(RoadTuning.MaxGoldenOnions));
                default: return "";
            }
        }

        internal static string QualityName(int quality)
        {
            switch ((Quality)quality)
            {
                case Quality.Fine: return Lang.T("Fine", "Tốt");
                case Quality.Gold: return Lang.T("Gold", "Vàng");
                default: return Lang.T("Normal", "Thường");
            }
        }

        /// <summary>A produce stack (Crop*10+Quality): "Tomatoes (Fine)", or just the crop when Normal.</summary>
        internal static string ProduceName(int produce)
        {
            Quality quality = RoadIds.QualityOf(produce);
            string crop = CropName((int)RoadIds.CropOf(produce));
            if (quality == Quality.Normal) return crop;
            return Lang.F("{0} ({1})", "{0} ({1})", crop, QualityName((int)quality));
        }

        internal static string UpgradeName(int upgrade)
        {
            switch ((Upgrade)upgrade)
            {
                case Upgrade.Whetstone: return Lang.T("Whetstone", "Đá mài");
                case Upgrade.DishRack: return Lang.T("Dish rack", "Giá úp đĩa");
                case Upgrade.GoodBoots: return Lang.T("Good boots", "Giày tốt");
                case Upgrade.CastIron: return Lang.T("Cast-iron pans", "Chảo gang");
                case Upgrade.BiggerPass: return Lang.T("Bigger pass", "Quầy giao rộng");
                case Upgrade.SeedShelf: return Lang.T("Seed shelf", "Kệ hạt giống");
                case Upgrade.Greenhouse: return Lang.T("Greenhouse", "Nhà kính");
                case Upgrade.BigLoadout: return Lang.T("Big loadout", "Hành trang lớn");
                case Upgrade.Insurance: return Lang.T("Insurance", "Bảo hiểm");
                default: return "?";
            }
        }

        internal static string UpgradeEffect(int upgrade)
        {
            float effect = upgrade >= 0 && upgrade < RoadTuning.UpgradeEffect.Length ? RoadTuning.UpgradeEffect[upgrade] : 0f;
            switch ((Upgrade)upgrade)
            {
                case Upgrade.Whetstone: return Lang.F("Chop {0}% faster per level.", "Thái nhanh hơn {0}% mỗi cấp.", Pct(effect));
                case Upgrade.DishRack: return Lang.F("Plates come back {0}% sooner per level.", "Đĩa trả về sớm hơn {0}% mỗi cấp.", Pct(effect));
                case Upgrade.GoodBoots: return Lang.F("Move {0}% faster per level.", "Di chuyển nhanh hơn {0}% mỗi cấp.", Pct(effect));
                case Upgrade.CastIron: return Lang.F("Food takes {0}% longer to burn per level.", "Đồ ăn lâu cháy hơn {0}% mỗi cấp.", Pct(effect));
                case Upgrade.BiggerPass: return Lang.T("Bring one more produce into a level per level.", "Mỗi cấp mang thêm một nông sản vào màn.");
                case Upgrade.SeedShelf: return Lang.T("One more farm plot per level.", "Mỗi cấp thêm một ô ruộng.");
                case Upgrade.Greenhouse:
                    return Lang.F("Crops grow one extra service when you win at Heat {0}+.", "Cây lớn thêm một lượt khi thắng ở Độ nóng {0} trở lên.", N(RoadTuning.GreenhouseHeat));
                case Upgrade.BigLoadout: return Lang.T("Passive budget +1 per level.", "Thêm 1 điểm kỹ năng bị động mỗi cấp.");
                case Upgrade.Insurance: return Lang.T("Start each chapter with +1 Reputation.", "Bắt đầu mỗi chương với +1 Danh tiếng.");
                default: return "";
            }
        }

        internal static string ConsumableName(int consumable)
        {
            switch ((Consumable)consumable)
            {
                case Consumable.SharpKnives: return Lang.T("Sharpened knives", "Dao mài sắc");
                case Consumable.ExtraCrew: return Lang.T("Extra crew", "Thêm phụ bếp");
                default: return "?";
            }
        }

        internal static string ConsumableEffect(int consumable)
        {
            switch ((Consumable)consumable)
            {
                case Consumable.SharpKnives: return Lang.T("The next level ignores Dull knives.", "Màn kế tiếp không bị Dao cùn.");
                case Consumable.ExtraCrew: return Lang.T("Removes one twist from the next level.", "Bỏ một biến cố khỏi màn kế tiếp.");
                default: return "";
            }
        }

        internal static string RelicName(int special)
        {
            SpecialInfo info = SpecialCatalog.Info((Special)special);
            return info != null ? info.Name : "?";
        }

        internal static string RelicText(int special)
        {
            SpecialInfo info = SpecialCatalog.Info((Special)special);
            return info != null ? info.Description : "";
        }

        internal static string Coins(int coins)
        {
            return Lang.F("{0} coins", "{0} xu", N(coins));
        }

        internal static string HeatLabel(int heat)
        {
            return Lang.F("Heat {0}", "Độ nóng {0}", N(heat));
        }

        internal static string Reputation(int value, int cap)
        {
            return Lang.F("Reputation {0}/{1}", "Danh tiếng {0}/{1}", N(value), N(cap));
        }

        internal static int RepCap(RoadSave save)
        {
            int onions = save != null && save.profile != null ? Mathf.Clamp(save.profile.goldenOnions, 0, RoadTuning.MaxGoldenOnions) : 0;
            return RoadTuning.RepCap + onions;
        }

        /// <summary>The chapter line of the top strip: "CHAPTER 2", "CHAPTER 2 - ROAD+1".</summary>
        internal static string Chapter(RoadSave save)
        {
            int chapter = save != null && save.run != null ? Mathf.Max(1, save.run.chapter) : 1;
            int plus = save != null && save.profile != null ? save.profile.roadPlus : 0;
            string line = plus > 0 ? Lang.F("CHAPTER {0} - ROAD+{1}", "CHƯƠNG {0} - CON ĐƯỜNG+{1}", N(chapter), N(plus))
                : Lang.F("CHAPTER {0}", "CHƯƠNG {0}", N(chapter));
            int best = save != null && save.profile != null ? save.profile.bestRoadPlus : 0;
            return best > 0 ? line + "  " + Lang.F("BEST ROAD+{0}", "KỶ LỤC CON ĐƯỜNG+{0}", N(best)) : line;
        }

        internal static string Waiting()
        {
            return Lang.T("Waiting for the host...", "Đang chờ chủ phòng...");
        }

        internal static string WaitingFor(string name)
        {
            return Lang.F("Waiting for {0}...", "Đang chờ {0}...", name);
        }

        internal static string Confirmed(int done, int total)
        {
            return Lang.F("{0}/{1} CONFIRMED", "{0}/{1} ĐÃ CHỐT", N(done), N(total));
        }

        internal static string TooDear()
        {
            return Lang.T("Not enough coins.", "Không đủ xu.");
        }

        internal static string SkillKind(int special)
        {
            SpecialInfo info = SpecialCatalog.Info((Special)special);
            if (info == null) return "";
            switch (info.Kind)
            {
                case SpecialKind.Active: return Lang.T("ACTIVE", "CHỦ ĐỘNG");
                case SpecialKind.Quirk: return Lang.T("QUIRK", "TẬT");
                default:
                    return info.Level > 0 ? Lang.F("PASSIVE - LEVEL {0}", "BỊ ĐỘNG - CẤP {0}", N(info.Level)) : Lang.T("PASSIVE", "BỊ ĐỘNG");
            }
        }

        // ---- lookups ----------------------------------------------------------------------------

        internal static RoadNode FindNode(RoadSave save, int id)
        {
            if (save == null || save.run == null || save.run.nodes == null || id < 0) return null;
            foreach (RoadNode node in save.run.nodes)
                if (node != null && node.id == id) return node;
            return null;
        }

        internal static bool Playable(RoadNode node)
        {
            return node != null && (node.type == (int)NodeType.Kitchen || node.type == (int)NodeType.Elite || node.type == (int)NodeType.Boss);
        }

        /// <summary>The node's twists as they will be played (Extra crew removes the first one).</summary>
        internal static List<int> PlayedTwists(RoadSave save, RoadNode node)
        {
            var twists = new List<int>();
            if (node == null || node.twists == null) return twists;
            twists.AddRange(node.twists);
            if (save != null && save.run != null && save.run.removedTwistNode == node.id && twists.Count > 0) twists.RemoveAt(0);
            return twists;
        }

        /// <summary>A node's kitchen name ("1-3"), in this machine's language.</summary>
        internal static string NodeLabel(RoadNode node)
        {
            return node != null && !string.IsNullOrEmpty(node.label) ? KitchenLabel(node.label) : "";
        }

        // The directory label is a text key ("Text.Menu.Level03"); saves keep the key, each machine looks it up.
        private static string KitchenLabel(string key)
        {
            if (!key.StartsWith("Text.", StringComparison.Ordinal)) return key;
            try
            {
                string text;
                if (Localization.Get(key, out text) && !string.IsNullOrEmpty(text) && text != key) return text;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Con đường đầu bếp: không dịch được tên bếp " + key + ": " + error.Message);
            }
            // Base-game kitchens are Level01..Level36, six to a world: Level03 is 1-3.
            int start = key.Length;
            while (start > 0 && char.IsDigit(key[start - 1])) start--;
            int n;
            if (start < key.Length && int.TryParse(key.Substring(start), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 1 && n <= 36)
                return N((n - 1) / 6 + 1) + "-" + N((n - 1) % 6 + 1);
            return key;
        }

        private static int Count(List<int> list, int value)
        {
            int count = 0;
            if (list == null) return 0;
            foreach (int item in list)
                if (item == value) count++;
            return count;
        }

        private static int ProduceCount(RoadSave save, int produce)
        {
            if (save == null || save.profile == null || save.profile.produce == null) return 0;
            int count = 0;
            foreach (Produce stack in save.profile.produce)
                if (stack != null && stack.crop * 10 + stack.quality == produce) count += stack.count;
            return count;
        }

        private static int FreePlots(RoadSave save)
        {
            int free = 0;
            if (save == null || save.profile == null || save.profile.plots == null) return 0;
            foreach (Plot plot in save.profile.plots)
                if (plot != null && plot.crop == 0) free++;
            return free;
        }

        private static int UpgradeLevel(RoadSave save, Upgrade upgrade)
        {
            if (save == null || save.profile == null || save.profile.upgrades == null || (int)upgrade >= save.profile.upgrades.Length) return 0;
            return save.profile.upgrades[(int)upgrade];
        }

        private static int MaxPremium(RoadSave save)
        {
            return RoadTuning.MaxPremium + UpgradeLevel(save, Upgrade.BiggerPass);
        }

        // ---- prompts ----------------------------------------------------------------------------

        /// <summary>The header plate's title for the current prompt.</summary>
        internal static string Title(RoadSession session, RoadSave save)
        {
            RoadPrompt prompt = session != null ? session.prompt : null;
            if (prompt == null) return Lang.T("CHEF'S ROAD", "CON ĐƯỜNG ĐẦU BẾP");
            switch ((PromptKind)prompt.kind)
            {
                case PromptKind.Map: return Lang.T("CHOOSE YOUR PATH", "CHỌN ĐƯỜNG ĐI");
                case PromptKind.Card: return CardTitle(prompt, save);
                case PromptKind.Results:
                    return session.mode == (int)RoadModeKind.Heat || session.last.target <= 0 ? Lang.T("RESULTS", "KẾT QUẢ")
                        : session.last.win ? Lang.T("TARGET REACHED!", "ĐẠT MỤC TIÊU!") : Lang.T("TARGET MISSED", "TRƯỢT MỤC TIÊU");
                case PromptKind.RelicPick: return Lang.T("CHOOSE A RELIC", "CHỌN BẢO VẬT");
                case PromptKind.RelicReplace: return Lang.T("TOO MANY RELICS", "QUÁ NHIỀU BẢO VẬT");
                case PromptKind.SkillPick:
                    return Lang.F("NEW SKILL FOR {0}", "KỸ NĂNG MỚI CHO {0}", RoadPlayers.NameOf(prompt.voter).ToUpperInvariant());
                case PromptKind.Pantry:
                    // args[0] == -1: the farm visited from the map (no node), never a Market.
                    if (Arg(prompt, 0, 0) == -1) return Lang.T("FARM", "NÔNG TRẠI");
                    return IsMarket(prompt) ? Lang.T("MARKET", "CHỢ") : Lang.T("PANTRY FARM", "NÔNG TRẠI");
                case PromptKind.Rest: return Lang.T("REST STOP", "TRẠM NGHỈ");
                case PromptKind.PreLevel: return Lang.T("BEFORE THE LEVEL", "TRƯỚC KHI VÀO BẾP");
                case PromptKind.Event: return RoadStory.EventTitle(Arg(prompt, 0, -1)).ToUpperInvariant();
                case PromptKind.Redirect: return Lang.T("ON THE WAY", "LÊN ĐƯỜNG");
                default: return Lang.T("CHEF'S ROAD", "CON ĐƯỜNG ĐẦU BẾP");
            }
        }

        /// <summary>A Pantry prompt that sells things (a Market node), not just the farm.</summary>
        internal static bool IsMarket(RoadPrompt prompt)
        {
            if (prompt == null || prompt.options == null) return false;
            foreach (int option in prompt.options)
            {
                int category = RoadIds.Category(option);
                if (category == RoadIds.BuySeed || category == RoadIds.BuyUpgrade || category == RoadIds.BuyBook || category == RoadIds.BuyConsumable)
                    return true;
            }
            return false;
        }

        private static int Arg(RoadPrompt prompt, int index, int fallback)
        {
            return prompt != null && prompt.args != null && index < prompt.args.Count ? prompt.args[index] : fallback;
        }

        private static string CardTitle(RoadPrompt prompt, RoadSave save)
        {
            var kind = (CardKind)Arg(prompt, 0, 0);
            if (kind == CardKind.NodeIntro)
            {
                RoadNode node = FindNode(save, save != null ? save.run.pendingNode : -1);
                if (node != null) return NodeName((NodeType)node.type).ToUpperInvariant();
            }
            return RoadStory.CardTitle(kind, Arg(prompt, 1, save != null ? save.run.chapter : 1)).ToUpperInvariant();
        }

        // A boss card's boss: the node about to be played, else the chapter's.
        private static int CardBoss(RoadPrompt prompt, RoadSave save)
        {
            RoadNode node = FindNode(save, save != null ? save.run.pendingNode : -1);
            if (node != null && node.boss > 0) return node.boss;
            int chapter = save != null ? Mathf.Clamp(save.run.chapter, 1, RoadTables.Chapters) : 1;
            return (int)RoadTables.BossOfChapter[chapter];
        }

        /// <summary>The text block under the title (empty on the map, which draws its graph there).</summary>
        internal static string Body(RoadSession session, RoadSave save)
        {
            RoadPrompt prompt = session != null ? session.prompt : null;
            if (prompt == null || save == null) return "";
            int cap = RepCap(save);
            switch ((PromptKind)prompt.kind)
            {
                case PromptKind.Card: return CardBody(prompt, session, save);
                case PromptKind.Results: return ResultsBody(session, save);
                case PromptKind.RelicPick:
                    return Lang.F("Pick one relic for the whole team. Relics last until the chapter ends; you can hold {0}.",
                        "Chọn một bảo vật cho cả đội. Bảo vật giữ tới hết chương; mang được tối đa {0}.", N(RoadTuning.MaxRelics));
                case PromptKind.RelicReplace:
                    return Lang.F("You can hold {0} relics. Drop one to take {1}, or leave {1} behind.",
                        "Chỉ mang được {0} bảo vật. Bỏ một cái để lấy {1}, hoặc để lại {1}.", N(RoadTuning.MaxRelics), RelicName(Arg(prompt, 0, 0)));
                case PromptKind.SkillPick:
                    return Lang.F("{0} unlocks one of these skills for good.", "{0} mở khóa vĩnh viễn một trong các kỹ năng này.", RoadPlayers.NameOf(prompt.voter));
                case PromptKind.Pantry: return FarmSummary(save);
                case PromptKind.Rest:
                    return Lang.F("Take a breather before the next kitchen. {0}.", "Nghỉ một chút trước bếp kế tiếp. {0}.", Reputation(save.run.reputation, cap));
                case PromptKind.PreLevel: return PreLevelBody(prompt, save);
                case PromptKind.Event: return RoadStory.EventText(Arg(prompt, 0, -1));
                case PromptKind.Redirect: return Heading(save, Arg(prompt, 0, save.run.pendingNode));
                default: return "";
            }
        }

        /// <summary>"Heading to 1-3...": shown while the host loads the chosen kitchen.</summary>
        internal static string Heading(RoadSave save, int nodeId)
        {
            RoadNode next = FindNode(save, nodeId);
            return next != null
                ? Lang.F("Heading to {0}...", "Đang tới {0}...", NodeLabel(next).Length > 0 ? NodeLabel(next) : NodeName((NodeType)next.type))
                : Lang.T("Heading to the next kitchen...", "Đang tới bếp kế tiếp...");
        }

        internal static string SameOption()
        {
            return Lang.T("Everyone must confirm the same option.", "Mọi người phải chốt cùng một lựa chọn.");
        }

        // The story text is RoadStory's (it already tells the boss rule and what a lost chapter keeps);
        // the game facts that change from run to run are added here.
        private static string CardBody(RoadPrompt prompt, RoadSession session, RoadSave save)
        {
            var kind = (CardKind)Arg(prompt, 0, 0);
            var text = new StringBuilder(RoadStory.CardText(kind, Arg(prompt, 1, save.run.chapter)) ?? "");
            switch (kind)
            {
                case CardKind.ChapterOpen:
                    Line(text, Reputation(save.run.reputation, RepCap(save)));
                    break;
                case CardKind.BossIntro:
                    Line(text, Lang.F("Losing costs {0} Reputation.", "Thua mất {0} Danh tiếng.", N(RoadTuning.BossLossRep)));
                    break;
                case CardKind.NodeIntro:
                    RoadNode node = FindNode(save, save.run.pendingNode);
                    if (node != null) Line(text, NodeInfo((NodeType)node.type));
                    break;
                case CardKind.Harvest:
                    if (session.last.harvested.Count > 0)
                        Line(text, Lang.F("Harvested: {0}", "Thu hoạch: {0}", ProduceList(session.last.harvested)));
                    break;
            }
            return text.ToString();
        }

        private static void Line(StringBuilder text, string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (text.Length > 0) text.Append('\n');
            text.Append(line);
        }

        private static string ProduceList(List<int> produce)
        {
            var text = new StringBuilder();
            foreach (int item in produce)
            {
                if (text.Length > 0) text.Append(", ");
                text.Append(ProduceName(item));
            }
            return text.ToString();
        }

        private static string CropList(List<int> crops)
        {
            var counts = new List<int>();
            var text = new StringBuilder();
            foreach (int crop in crops)
            {
                if (counts.Contains(crop)) continue;
                counts.Add(crop);
                if (text.Length > 0) text.Append(", ");
                int count = Count(crops, crop);
                text.Append(count > 1 ? Lang.F("{0} x{1}", "{0} x{1}", CropName(crop), N(count)) : CropName(crop));
            }
            return text.ToString();
        }

        /// <summary>The results screen's lines: score against target, win or loss, Reputation, coins, farm.</summary>
        internal static string ResultsBody(RoadSession session, RoadSave save)
        {
            RoadResult last = session.last;
            var text = new StringBuilder();
            if (last.target > 0) Line(text, Lang.F("Score {0} of {1}", "Điểm {0} / {1}", N(last.score), N(last.target)));
            else Line(text, Lang.F("Score {0}", "Điểm {0}", N(last.score)));
            if (session.mode == (int)RoadModeKind.Heat)
            {
                // The strip above already shows the Heat.
                if (session.level.twists.Count > 0) Line(text, Lang.F("Twists: {0}", "Biến cố: {0}", TwistList(session.level.twists)));
                return text.ToString();
            }
            if (last.target > 0)
            {
                int percent = Mathf.RoundToInt(100f * last.score / last.target);
                // A boss rule can fail a level whatever the score (the Gauntlet's halfway check).
                Line(text, last.win
                    ? Lang.F("Won at {0}% of the target.", "Thắng với {0}% mục tiêu.", N(percent))
                    : percent >= 100
                        ? Lang.F("Lost to the boss's rule ({0}% of the target).", "Thua vì luật của trùm ({0}% mục tiêu).", N(percent))
                        : Lang.F("Lost at {0}% of the target.", "Thua với {0}% mục tiêu.", N(percent)));
            }
            int cap = RepCap(save);
            if (last.repDelta != 0)
                Line(text, Lang.F("Reputation {0} (now {1}/{2})", "Danh tiếng {0} (còn {1}/{2})", Signed(last.repDelta), N(save.run.reputation), N(cap)));
            else Line(text, Reputation(save.run.reputation, cap));
            if (last.coins != 0)
                Line(text, Lang.F("{0} coins (now {1})", "{0} xu (đang có {1})", Signed(last.coins), N(save.profile.coins)));
            if (last.harvested.Count > 0) Line(text, Lang.F("Harvested: {0}", "Thu hoạch: {0}", ProduceList(last.harvested)));
            if (last.seedsGained.Count > 0) Line(text, Lang.F("Seeds: {0}", "Hạt giống: {0}", CropList(last.seedsGained)));
            if (last.chapterCleared) Line(text, Lang.T("Chapter cleared!", "Đã vượt qua chương!"));
            if (last.chapterLost) Line(text, Lang.T("Reputation ran out: the chapter starts over.", "Hết Danh tiếng: chương này phải chơi lại từ đầu."));
            return text.ToString();
        }

        /// <summary>Coins, seeds, produce and plots, for the Pantry's body.</summary>
        internal static string FarmSummary(RoadSave save)
        {
            RoadProfile profile = save.profile;
            var text = new StringBuilder();
            var plots = new StringBuilder();
            foreach (Plot plot in profile.plots)
            {
                if (plot == null) continue;
                if (plots.Length > 0) plots.Append(", ");
                if (plot.crop == 0) plots.Append(Lang.T("empty", "trống"));
                else
                {
                    int services = RoadTuning.CropServices[Mathf.Clamp(plot.crop, 0, RoadTuning.CropServices.Length - 1)];
                    plots.Append(Lang.F("{0} {1}/{2}", "{0} {1}/{2}", CropName(plot.crop), N(plot.services), N(services)));
                }
            }
            Line(text, Lang.F("{0}. Plots: {1}", "{0}. Ô ruộng: {1}", Coins(profile.coins), plots.ToString()));
            var produce = new StringBuilder();
            foreach (Produce stack in profile.produce)
            {
                if (stack == null || stack.count <= 0) continue;
                if (produce.Length > 0) produce.Append(", ");
                produce.Append(Lang.F("{0} x{1}", "{0} x{1}", ProduceName(stack.crop * 10 + stack.quality), N(stack.count)));
            }
            string seeds = CropList(profile.seeds);
            Line(text, Lang.F("Seeds: {0}. Produce: {1}", "Hạt giống: {0}. Nông sản: {1}",
                seeds.Length > 0 ? seeds : Lang.T("none", "không có"), produce.Length > 0 ? produce.ToString() : Lang.T("none", "không có")));
            return text.ToString();
        }

        private static string PreLevelBody(RoadPrompt prompt, RoadSave save)
        {
            var text = new StringBuilder();
            RoadNode node = FindNode(save, Arg(prompt, 0, save.run.pendingNode));
            if (node != null)
            {
                List<int> twists = PreviewTwists(save, node, prompt.args);
                string head = Lang.F("{0}  {1}  {2}", "{0}  {1}  {2}", NodeLabel(node), NodeName((NodeType)node.type), HeatLabel(node.heat));
                if (twists.Count > 0) head = Lang.F("{0}. Twists: {1}", "{0}. Biến cố: {1}", head, TwistList(twists));
                Line(text, head);
                int target = PreviewTarget(node, twists);
                if (target > 0) Line(text, Lang.F("Target: {0} points", "Mục tiêu: {0} điểm", N(target)));
                if (node.boss > 0) Line(text, Lang.F("{0}: {1}", "{0}: {1}", BossName(node.boss), BossRule(node.boss)));
            }
            Line(text, Lang.F("Bring up to {0} produce for premium orders, then start.", "Mang tối đa {0} nông sản cho đơn cao cấp, rồi vào bếp.", N(MaxPremium(save))));
            return text.ToString();
        }

        // The twists RoadFlow.ConfigureLevel will give this node: PlayedTwists, Extra crew taken now
        // (PreLevel args), and an armed event bet.
        private static List<int> PreviewTwists(RoadSave save, RoadNode node, List<int> taken)
        {
            List<int> twists = PlayedTwists(save, node);
            if (taken != null && taken.Contains(RoadIds.Code(RoadIds.UseConsumable, (int)Consumable.ExtraCrew)) &&
                save.run.removedTwistNode != node.id && twists.Count > 0)
                twists.RemoveAt(0);
            if ((taken != null && taken.Contains(RoadIds.Code(RoadIds.UseConsumable, (int)Consumable.SharpKnives))) || save.run.sharpKnives > 0)
                twists.Remove((int)Twist.DullKnives);
            int bet = RoadFlow.ArmedBetTwist(save.run);
            if (bet > 0 && !twists.Contains(bet)) twists.Add(bet);
            return twists;
        }

        /// <summary>The score target a node will get, as RoadFlow.Target computes it (quietly); 0 when unknown.</summary>
        private static int PreviewTarget(RoadNode node, List<int> twists)
        {
            if (!Playable(node)) return 0;
            SceneDirectoryData.PerPlayerCountDirectoryEntry variant = RoadMap.VariantAt(node.sceneIndex);
            int top = variant != null ? variant.ThreeStarScore : 0;
            if (top <= 0) return 0;
            return Mathf.RoundToInt(top * (1f + RoadTuning.TargetPerHeat * node.heat) * RoadTuning.TwistFactor(twists));
        }

        // ---- options ----------------------------------------------------------------------------

        /// <summary>What the card of <paramref name="option"/> says on the current prompt.</summary>
        internal static RoadOptionText Option(RoadSession session, RoadSave save, int option)
        {
            var o = new RoadOptionText();
            RoadPrompt prompt = session.prompt;
            switch ((PromptKind)prompt.kind)
            {
                case PromptKind.Map: MapOption(o, save, option); break;
                case PromptKind.Card:
                case PromptKind.Results:
                    o.Title = Lang.T("Continue", "Tiếp tục");
                    break;
                case PromptKind.RelicPick:
                    if (option == RoadIds.SkillInstead)
                    {
                        o.Title = Lang.T("A skill instead", "Lấy kỹ năng");
                        o.Body = Lang.T("Each chef unlocks a new skill instead of taking a relic.", "Mỗi đầu bếp mở khóa một kỹ năng mới thay vì lấy bảo vật.");
                        o.Footer = Lang.T("SKILL FOR EACH CHEF", "KỸ NĂNG CHO MỖI NGƯỜI");
                    }
                    else RelicOption(o, option, Lang.T("RELIC - WHOLE TEAM", "BẢO VẬT - CẢ ĐỘI"));
                    break;
                case PromptKind.RelicReplace:
                    if (option == RoadIds.Leave)
                    {
                        o.Title = Lang.T("Keep my relics", "Giữ bảo vật cũ");
                        o.Body = Lang.F("Leave {0} behind.", "Để lại {0}.", RelicName(Arg(prompt, 0, 0)));
                    }
                    else
                    {
                        RelicOption(o, option, Lang.T("DROP THIS ONE", "BỎ CÁI NÀY"));
                        o.Title = Lang.F("Drop {0}", "Bỏ {0}", RelicName(option));
                    }
                    break;
                case PromptKind.SkillPick:
                    o.Title = RelicName(option);
                    o.Body = RelicText(option);
                    o.Footer = SkillKind(option);
                    break;
                case PromptKind.Pantry: PantryOption(o, save, option); break;
                case PromptKind.Rest: RestOption(o, save, option); break;
                case PromptKind.PreLevel: PreLevelOption(o, prompt, save, option); break;
                case PromptKind.Event:
                    o.Title = RoadStory.EventChoice(Arg(prompt, 0, -1), option);
                    o.Body = RoadStory.EventChoiceHint(Arg(prompt, 0, -1), option);
                    break;
                default:
                    o.Title = option == RoadIds.Leave ? Lang.T("Continue", "Tiếp tục") : N(option);
                    break;
            }
            return o;
        }

        private static void RelicOption(RoadOptionText o, int special, string footer)
        {
            o.Title = RelicName(special);
            o.Body = RelicText(special);
            o.Footer = footer;
        }

        private static void MapOption(RoadOptionText o, RoadSave save, int id)
        {
            if (id == RoadIds.VisitFarm)
            {
                o.Title = Lang.T("Visit the farm", "Ghé nông trại");
                o.Body = Lang.T("Plant seeds and sell produce. You stay where you are on the map.",
                    "Gieo hạt và bán nông sản. Vẫn ở nguyên chỗ trên bản đồ.");
                return;
            }
            RoadNode node = FindNode(save, id);
            if (node == null)
            {
                o.Title = "?";
                return;
            }
            var type = (NodeType)node.type;
            string label = NodeLabel(node);
            o.Title = label.Length > 0 ? Lang.F("{0}  {1}", "{0}  {1}", label, NodeName(type)) : NodeName(type);
            if (type == NodeType.Boss)
            {
                o.Title = Lang.F("{0}  {1}", "{0}  {1}", label, BossName(node.boss));
                o.Body = BossRule(node.boss);
            }
            else if (Playable(node))
            {
                List<int> twists = PlayedTwists(save, node);
                o.Body = twists.Count > 0 ? TwistList(twists) + "\n" + TwistEffect(twists[0]) : NodeInfo(type);
                if (twists.Count > 1) o.Body = TwistList(twists);
            }
            else o.Body = NodeInfo(type);
            if (!Playable(node)) return;
            List<int> played = PreviewTwists(save, node, null);
            int count = played.Count;
            o.Footer = count > 0
                ? Lang.F("HEAT {0} - {1} TWISTS", "ĐỘ NÓNG {0} - {1} BIẾN CỐ", N(node.heat), N(count))
                : Lang.F("HEAT {0}", "ĐỘ NÓNG {0}", N(node.heat));
            int target = PreviewTarget(node, played);
            if (target > 0) o.Footer += Lang.F(" - TARGET {0}", " - MỤC TIÊU {0}", N(target));
        }

        private static void Price(RoadOptionText o, int option)
        {
            int price = RoadFarm.Price(option);
            o.Dim = !RoadFarm.Affordable(option);
            o.Footer = Lang.F("{0} COINS", "{0} XU", N(price));
        }

        private static void PantryOption(RoadOptionText o, RoadSave save, int option)
        {
            int category = RoadIds.Category(option);
            int value = RoadIds.Value(option);
            if (option == RoadIds.Leave)
            {
                o.Title = Lang.T("Leave", "Rời đi");
                o.Body = Lang.T("Back to the road.", "Quay lại con đường.");
                return;
            }
            if (category == RoadIds.BuySeed)
            {
                o.Title = Lang.F("{0} seed", "Hạt {0}", CropName(value));
                int services = RoadTuning.CropServices[Mathf.Clamp(value, 0, RoadTuning.CropServices.Length - 1)];
                o.Body = Lang.F("Grows in {0} levels. {1}", "Lớn sau {0} màn. {1}", N(services), CropUse(value));
                Price(o, option);
            }
            else if (category == RoadIds.BuyUpgrade)
            {
                int level = UpgradeLevel(save, (Upgrade)value);
                int max = value >= 0 && value < RoadTuning.UpgradeMax.Length ? RoadTuning.UpgradeMax[value] : 0;
                o.Title = Lang.F("{0} {1}/{2}", "{0} {1}/{2}", UpgradeName(value), N(Mathf.Min(level + 1, max)), N(max));
                o.Body = UpgradeEffect(value);
                if (level >= max)
                {
                    o.Dim = true;
                    o.Footer = Lang.T("MAX", "TỐI ĐA");
                }
                else Price(o, option);
            }
            else if (category == RoadIds.BuyBook)
            {
                int chef = RoadIds.BookChef(option);
                int tier = RoadIds.BookTier(option);
                string name = "?";
                if (chef >= 0 && chef < save.profile.chefs.Count)
                {
                    ChefProfile profile = save.profile.chefs[chef];
                    name = !string.IsNullOrEmpty(profile.name) ? profile.name : RoadPlayers.NameOf(profile.key);
                }
                o.Title = tier > 0 ? Lang.F("Recipe book {0} for {1}", "Sách công thức {0} cho {1}", Tier(tier), name)
                    : Lang.F("Recipe book for {0}", "Sách công thức cho {0}", name);
                o.Body = TierText(tier);
                Price(o, option);
            }
            else if (category == RoadIds.BuyConsumable)
            {
                o.Title = ConsumableName(value);
                o.Body = Lang.F("{0} You have {1}.", "{0} Đang có {1}.", ConsumableEffect(value), N(Count(save.profile.consumables, value)));
                Price(o, option);
            }
            else if (category == RoadIds.Plant)
            {
                int seeds = Count(save.profile.seeds, value);
                int free = FreePlots(save);
                o.Title = Lang.F("Plant {0}", "Gieo {0}", CropName(value));
                o.Body = Lang.F("{0} seeds left. {1}", "Còn {0} hạt. {1}", N(seeds), CropUse(value));
                o.Footer = Lang.F("{0} EMPTY PLOTS", "{0} Ô TRỐNG", N(free));
                o.Dim = seeds <= 0 || free <= 0;
            }
            else if (category == RoadIds.Sell)
            {
                var crop = (Crop)(value / 10);
                var quality = (Quality)(value % 10);
                o.Title = Lang.F("Sell {0}", "Bán {0}", ProduceName(value));
                o.Body = Lang.F("You have {0}. {1}", "Đang có {0}. {1}", N(ProduceCount(save, value)), CropUse((int)crop));
                o.Footer = Lang.F("+{0} COINS", "+{0} XU", N(RoadTuning.SalePrice(crop, quality)));
                o.Dim = ProduceCount(save, value) <= 0;
            }
            else o.Title = N(option);
        }

        private static string Tier(int tier)
        {
            switch (tier)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                default: return "";
            }
        }

        private static string TierText(int tier)
        {
            switch (tier)
            {
                case 1: return Lang.T("Unlock a level 1 passive or a quirk of their choice.", "Mở khóa một kỹ năng bị động cấp 1 hoặc một tật tự chọn.");
                case 2: return Lang.T("Unlock a level 2 passive or an active of their choice.", "Mở khóa một kỹ năng bị động cấp 2 hoặc một kỹ năng chủ động tự chọn.");
                case 3: return Lang.T("Unlock a level 3 passive of their choice.", "Mở khóa một kỹ năng bị động cấp 3 tự chọn.");
                default: return Lang.T("Unlock a skill of their choice.", "Mở khóa một kỹ năng tự chọn.");
            }
        }

        private static void RestOption(RoadOptionText o, RoadSave save, int option)
        {
            int cap = RepCap(save);
            if (option == RoadIds.RestHeal)
            {
                o.Title = Lang.T("Rest", "Nghỉ ngơi");
                o.Body = Lang.F("+{0} Reputation.", "+{0} Danh tiếng.", N(RoadTuning.RestHeal));
                o.Footer = Reputation(save.run.reputation, cap).ToUpperInvariant();
                o.Dim = save.run.reputation >= cap;
            }
            else if (option == RoadIds.RestSeed)
            {
                o.Title = Lang.T("Tend the garden", "Chăm vườn");
                o.Body = Lang.T("Plant a free seed in an empty plot.", "Gieo miễn phí một hạt giống vào ô trống.");
                int free = FreePlots(save);
                o.Footer = Lang.F("{0} EMPTY PLOTS", "{0} Ô TRỐNG", N(free));
                o.Dim = free <= 0;
            }
            else if (option == RoadIds.Leave) o.Title = Lang.T("Move on", "Đi tiếp");
            else o.Title = N(option);
        }

        // NEEDS (RoadFlow): PreLevel prompt.args = [node id, then RoadFarm's pending choice as option codes: each
        // PendingPremium item as its Bring code (repeated per item), each boost and Peppers as its Bring code, each
        // PendingConsumables entry as its UseConsumable code, Supplies once per PendingSupplies], refreshed after each
        // ApplyPreLevel, so every machine sees what is taken (RoadFarm's Pending* live on the host only).
        private static void PreLevelOption(RoadOptionText o, RoadPrompt prompt, RoadSave save, int option)
        {
            int category = RoadIds.Category(option);
            int value = RoadIds.Value(option);
            int taken = Count(prompt.args, option);
            o.Selected = taken > 0;
            if (option == RoadIds.Leave)
            {
                o.Selected = false;
                o.Title = Lang.T("Start the level", "Vào bếp");
                o.Body = Lang.T("Go to the skill screen and cook.", "Sang màn chọn kỹ năng rồi nấu.");
            }
            else if (category == RoadIds.Bring && Array.IndexOf(RoadTables.PremiumCrops, value / 10) >= 0)
            {
                var quality = (Quality)(value % 10);
                bool saffron = value / 10 == (int)Crop.Saffron;
                float factor = saffron ? RoadTuning.SaffronPremiumFactor : RoadTuning.PremiumFactor[Mathf.Clamp((int)quality, 0, 2)];
                int owned = ProduceCount(save, value);
                int brought = 0;
                foreach (int arg in prompt.args)
                    if (RoadIds.Category(arg) == RoadIds.Bring && Array.IndexOf(RoadTables.PremiumCrops, RoadIds.Value(arg) / 10) >= 0) brought++;
                o.Title = Lang.F("Bring {0}", "Mang {0}", ProduceName(value));
                o.Body = Lang.F("Each turns {0} orders premium: x{1} score. You have {2}.", "Mỗi món biến {0} đơn thành đơn cao cấp: x{1} điểm. Đang có {2}.",
                    N(RoadTuning.PremiumOrdersEach), Factor(factor), N(owned));
                o.Footer = Lang.F("TAKING {0} - {1}/{2} SLOTS", "MANG {0} - {1}/{2} CHỖ", N(taken), N(brought), N(MaxPremium(save)));
                o.Dim = taken == 0 && (brought >= MaxPremium(save) || owned <= 0);
            }
            else if (category == RoadIds.Bring)
            {
                o.Title = Lang.F("Use {0}", "Dùng {0}", CropName(value / 10));
                o.Body = CropUse(value / 10);
                o.Footer = taken > 0 ? Lang.T("ON", "ĐÃ CHỌN") : Lang.F("YOU HAVE {0}", "ĐANG CÓ {0}", N(CropCount(save, value / 10)));
            }
            else if (option == RoadIds.Supplies)
            {
                o.Selected = false;
                o.Title = Lang.T("Extra supplies", "Thêm nguyên liệu");
                o.Body = Lang.F("Spend 1 spare produce: +{0} items in every crate.", "Dùng 1 nông sản dư: mỗi thùng thêm {0} món.", N(RoadTuning.SuppliesStep));
                o.Footer = Lang.F("+{0} PER CRATE", "MỖI THÙNG +{0}", N(taken * RoadTuning.SuppliesStep));
            }
            else if (category == RoadIds.UseConsumable)
            {
                o.Title = Lang.F("Use {0}", "Dùng {0}", ConsumableName(value));
                o.Body = ConsumableEffect(value);
                o.Footer = taken > 0 ? Lang.T("ON", "ĐÃ CHỌN") : Lang.F("YOU HAVE {0}", "ĐANG CÓ {0}", N(Count(save.profile.consumables, value)));
            }
            else o.Title = N(option);
        }

        private static int CropCount(RoadSave save, int crop)
        {
            int count = 0;
            foreach (Produce stack in save.profile.produce)
                if (stack != null && stack.crop == crop) count += stack.count;
            return count;
        }

        // ---- HUD ---------------------------------------------------------------------------------

        internal static string HudScore(int score, int target)
        {
            if (target > 0) return Lang.F("{0} / {1}", "{0} / {1}", N(score), N(target));
            return Lang.F("SCORE {0}", "ĐIỂM {0}", N(score));
        }

        internal static string HudHeat(int heat)
        {
            return Lang.F("HEAT {0}", "ĐỘ NÓNG {0}", N(heat));
        }

        internal static string HudTarget()
        {
            return Lang.T("TARGET", "MỤC TIÊU");
        }

        // ---- legend -----------------------------------------------------------------------------

        internal static string LegendMove()
        {
            return Lang.T("MOVE", "DI CHUYỂN");
        }

        internal static string LegendConfirm()
        {
            return Lang.T("CONFIRM", "CHỐT");
        }

        internal static string LegendUndo()
        {
            return Lang.T("UNDO", "BỎ CHỐT");
        }

        /// <summary>Host only: holding Skip decides the prompt with the host's cursor (a remote player who never answers).</summary>
        internal static string LegendForce()
        {
            return Lang.T("HOLD: DECIDE FOR ALL", "GIỮ: CHỐT CHO CẢ PHÒNG");
        }

        internal static string MapDone()
        {
            return Lang.T("DONE", "XONG");
        }

        internal static string MapHere()
        {
            return Lang.T("YOU ARE HERE", "BẠN Ở ĐÂY");
        }
    }
}
