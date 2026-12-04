using System.Collections.Generic;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// The Road's story: Inspector Grimsby has downgraded every restaurant in the kingdom, and the two
    /// chefs win them back region by region, ending in the inspector's own test kitchen. Story cards
    /// (chapter openings, boss intros, chapter cleared or lost, Road+, the end) and Event cards with
    /// two choices each. Every machine builds its own text from ids; nothing here is sent as text.
    /// </summary>
    internal static class RoadStory
    {
        // ---- story cards ----------------------------------------------------------------------

        /// <summary>A card's title. <paramref name="chapter"/> is the chapter (1..6), or the new tier for RoadPlusStart.</summary>
        internal static string CardTitle(CardKind kind, int chapter)
        {
            switch (kind)
            {
                case CardKind.ChapterOpen:
                    switch (chapter)
                    {
                        case 1: return Lang.T("Chapter 1: Riverside Row", "Chương 1: Phố Ven Sông");
                        case 2: return Lang.T("Chapter 2: The Ember Hills", "Chương 2: Đồi Than Hồng");
                        case 3: return Lang.T("Chapter 3: Hushwood", "Chương 3: Rừng Lặng");
                        case 4: return Lang.T("Chapter 4: The Dustbowl Flats", "Chương 4: Đồng Bụi");
                        case 5: return Lang.T("Chapter 5: Twin Bridges", "Chương 5: Cầu Song Sinh");
                        default: return Lang.T("Chapter 6: The Capital", "Chương 6: Kinh Thành");
                    }
                case CardKind.BossIntro:
                    switch (BossOf(chapter))
                    {
                        case Boss.Rush: return Lang.T("Boss: The Rush", "Trùm: Cơn Lốc");
                        case Boss.Inferno: return Lang.T("Boss: The Inferno", "Trùm: Lò Lửa");
                        case Boss.BlindCritic: return Lang.T("Boss: The Blind Critic", "Trùm: Nhà Phê Bình Mù");
                        case Boss.Famine: return Lang.T("Boss: The Famine", "Trùm: Nạn Đói");
                        case Boss.Split: return Lang.T("Boss: The Split", "Trùm: Chia Đôi");
                        default: return Lang.T("Boss: The Gauntlet", "Trùm: Thử Thách Cuối");
                    }
                case CardKind.ChapterCleared: return Lang.F("Chapter {0} cleared!", "Đã qua chương {0}!", chapter);
                case CardKind.ChapterLost: return Lang.T("Chapter lost", "Thua chương");
                case CardKind.RoadPlusStart: return Lang.F("Road+{0}", "Con đường+{0}", chapter);
                case CardKind.StoryEnd: return Lang.T("The kingdom eats well again", "Vương quốc lại được ăn ngon");
                case CardKind.Harvest: return Lang.T("Harvest", "Thu hoạch");
                default: return Lang.T("On the road", "Trên đường");
            }
        }

        /// <summary>A card's text (2-4 sentences). <paramref name="chapter"/> as in <see cref="CardTitle"/>.</summary>
        internal static string CardText(CardKind kind, int chapter)
        {
            switch (kind)
            {
                case CardKind.ChapterOpen: return OpeningText(chapter);
                case CardKind.BossIntro: return BossText(chapter);
                case CardKind.ChapterCleared: return ClearedText(chapter);
                case CardKind.ChapterLost:
                    return Lang.T("Your Reputation is gone. The locals stop answering the door, and the van smells faintly of failure. " +
                        "You start this chapter again on a new map: unlocks, coins, upgrades and the farm are all still yours, only this chapter's relics are lost.",
                        "Danh tiếng đã cạn. Dân địa phương không thèm mở cửa nữa, và chiếc xe tải phảng phất mùi thất bại. " +
                        "Các bạn bắt đầu lại chương này trên một bản đồ mới: mở khóa, xu, nâng cấp và nông trại vẫn còn nguyên, chỉ mất các bảo vật của chương này.");
                case CardKind.RoadPlusStart:
                    return Lang.F("The kingdom wants more. Every level is {0} Heat hotter, the twists come from the whole pool and the rewards are bigger. " +
                        "Each of you picks a new skill for the road.",
                        "Vương quốc vẫn muốn thêm nữa. Mọi màn nóng hơn {0} bậc Độ nóng, biến cố rút từ toàn bộ danh sách và phần thưởng lớn hơn. " +
                        "Mỗi người chọn một kỹ năng mới cho chặng đường.", chapter);
                case CardKind.StoryEnd:
                    return Lang.T("Grimsby's grey stickers come off the doors one by one, and every kitchen in the kingdom has its stars back. " +
                        "The two of you sit on the van's roof with two bowls of noodles and, for once, nothing is on fire. " +
                        "Then a new envelope arrives: Grimsby has a boss, and the boss wants a rematch.",
                        "Từng nhãn xám của Grimsby được bóc khỏi cửa, và mọi căn bếp trong vương quốc đều lấy lại sao của mình. " +
                        "Hai bạn ngồi trên nóc xe tải với hai bát mì, và lần này chẳng có gì đang cháy cả. " +
                        "Rồi một phong thư mới gửi đến: Grimsby cũng có sếp, và sếp muốn đấu lại.");
                case CardKind.Harvest:
                    return Lang.T("The farm had a good week. Fresh produce is waiting in the Pantry.",
                        "Nông trại vừa qua một tuần bội thu. Nông sản tươi đang chờ trong Kho bếp.");
                default:
                    return Lang.T("The road goes on. Every kitchen on it has a story, and most of them involve shouting.",
                        "Con đường vẫn tiếp tục. Căn bếp nào trên đường cũng có chuyện để kể, và phần lớn là chuyện la hét.");
            }
        }

        /// <summary>A Card prompt's text from its args ([CardKind, chapter or tier]), as RoadText asks for it.</summary>
        internal static string CardText(CardKind kind, IList<int> args)
        {
            return CardText(kind, args != null && args.Count > 1 ? args[1] : 1);
        }

        /// <summary>RoadText's names for <see cref="EventChoice"/> and <see cref="EventChoiceHint"/>.</summary>
        internal static string ChoiceTitle(int id, int choice)
        {
            return EventChoice(id, choice);
        }

        internal static string ChoiceText(int id, int choice)
        {
            return EventChoiceHint(id, choice);
        }

        private static Boss BossOf(int chapter)
        {
            if (chapter < 1 || chapter >= RoadTables.BossOfChapter.Length) return Boss.Gauntlet;
            return RoadTables.BossOfChapter[chapter];
        }

        private static string OpeningText(int chapter)
        {
            switch (chapter)
            {
                case 1:
                    return Lang.T("A letter with a red stamp: Inspector Grimsby has downgraded every restaurant in the kingdom, yours included. " +
                        "Two chefs, one battered van and a lot of pride. First stop is Riverside Row, where the kitchens are fast and the customers are faster.",
                        "Một lá thư đóng dấu đỏ: thanh tra Grimsby đã hạ hạng mọi nhà hàng trong vương quốc, kể cả quán của các bạn. " +
                        "Hai đầu bếp, một chiếc xe tải cũ kỹ và cả một bầu tự trọng. Điểm dừng đầu tiên là Phố Ven Sông, nơi bếp đã nhanh mà khách còn nhanh hơn.");
                case 2:
                    return Lang.T("The Ember Hills smell of smoke and caramel. The locals say Grimsby once fined a cook here for \"excessive sizzle\". " +
                        "Watch the pans: up here everything burns a little sooner.",
                        "Đồi Than Hồng thơm mùi khói và đường thắng. Dân ở đây kể Grimsby từng phạt một đầu bếp vì tội \"xèo xèo quá mức\". " +
                        "Coi chừng chảo: trên này thứ gì cũng cháy sớm hơn một chút.");
                case 3:
                    return Lang.T("In Hushwood nobody speaks above a whisper, and the tickets arrive half written. " +
                        "Grimsby's favourite critic lives here and has never once smiled. Cook as if someone is always watching, because someone is.",
                        "Ở Rừng Lặng không ai nói to hơn tiếng thì thầm, và phiếu gọi món đến tay chỉ viết một nửa. " +
                        "Nhà phê bình ruột của Grimsby sống ở đây và chưa từng mỉm cười lấy một lần. Hãy nấu như thể luôn có người đang nhìn, vì đúng là có thật.");
                case 4:
                    return Lang.T("The Dustbowl Flats ran out of almost everything the day Grimsby closed the markets. " +
                        "Crates here are counted, not filled. Bring what you grew, and waste nothing.",
                        "Đồng Bụi gần như cạn sạch mọi thứ từ ngày Grimsby đóng cửa các khu chợ. " +
                        "Thùng nguyên liệu ở đây được đếm từng món chứ không đổ đầy. Mang theo những gì các bạn trồng được, và đừng phí thứ gì.");
                case 5:
                    return Lang.T("Twin Bridges is one town split by a river and a very old feud. Each bank swears the other can't cook. " +
                        "Swap jobs without a fuss, and maybe the two sides will finally agree on something.",
                        "Cầu Song Sinh là một thị trấn bị chia đôi bởi một con sông và một mối thù rất cũ. Bờ nào cũng thề bờ kia không biết nấu ăn. " +
                        "Đổi việc cho nhau không cằn nhằn, biết đâu hai bên cuối cùng sẽ chịu đồng ý với nhau một lần.");
                default:
                    return Lang.T("The Capital, at last. Every street has a restaurant with Grimsby's grey sticker on the door. " +
                        "Rumour says his own test kitchen sits behind the palace, and nobody has ever passed it.",
                        "Cuối cùng cũng đến Kinh Thành. Con phố nào cũng có nhà hàng dán nhãn xám của Grimsby trên cửa. " +
                        "Người ta đồn bếp thử nghiệm của chính ông ta nằm sau cung điện, và chưa ai từng vượt qua.");
            }
        }

        private static string BossText(int chapter)
        {
            switch (BossOf(chapter))
            {
                case Boss.Rush:
                    return Lang.F("Riverside Row's busiest kitchen opens its doors and the queue never ends. Rush hour is on, " +
                        "and every {0} seconds new orders come even sooner. Don't blink.",
                        "Căn bếp đông khách nhất Phố Ven Sông mở cửa và hàng người không bao giờ dứt. Giờ cao điểm đang bật, " +
                        "và cứ mỗi {0} giây đơn mới lại đến sớm hơn nữa. Đừng chớp mắt.", (int)RoadTuning.RushEvery);
                case Boss.Inferno:
                    return Lang.F("The Inferno's owner calls the fire brigade \"a suggestion\". Hot pans are on, and a stove bursts into flames every {0} seconds. " +
                        "A fire left burning for {1} seconds costs 1 Reputation.",
                        "Chủ quán Lò Lửa gọi đội cứu hỏa là \"một lời gợi ý\". Chảo nóng đang bật, và cứ mỗi {0} giây lại có một bếp bùng cháy. " +
                        "Để lửa cháy quá {1} giây sẽ mất 1 Danh tiếng.", (int)RoadTuning.InfernoFireEvery, (int)RoadTuning.InfernoBurnLimit);
                case Boss.BlindCritic:
                    return Lang.T("The Blind Critic can't read the menu and doesn't need to. Blind tickets and Harsh critic are on. " +
                        "Every third order is a critic order: served, it scores triple; left to expire, it costs 1 Reputation.",
                        "Nhà Phê Bình Mù không đọc được thực đơn và cũng chẳng cần. Phiếu mù và Giám khảo khó tính đang bật. " +
                        "Cứ đơn thứ ba là một đơn của nhà phê bình: phục vụ kịp thì được gấp ba điểm, để hết hạn thì mất 1 Danh tiếng.");
                case Boss.Famine:
                    return Lang.F("The Famine's pantry has cobwebs older than you. Short stock is on and the crates start nearly empty. " +
                        "Every dish you serve puts {0} items back into a random crate.",
                        "Kho của Nạn Đói có mạng nhện còn già hơn các bạn. Thiếu hàng đang bật và các thùng nguyên liệu gần như trống từ đầu. " +
                        "Mỗi món phục vụ xong sẽ trả {0} nguyên liệu vào một thùng ngẫu nhiên.", RoadTuning.FamineRefill);
                case Boss.Split:
                    return Lang.F("The Split is two kitchens glued together with a grudge. Split duties and One-trick are on, " +
                        "and every {0} seconds the two of you swap duties.",
                        "Chia Đôi là hai căn bếp dính lại với nhau bằng một mối hận. Chia việc và Một chiêu đang bật, " +
                        "và cứ mỗi {0} giây hai bạn lại đổi nhiệm vụ cho nhau.", (int)RoadTuning.SplitSwapEvery);
                default:
                    return Lang.F("Behind the palace, Inspector Grimsby's test kitchen. A new twist joins every {0} seconds, up to {1} at once. " +
                        "Reach half the target by half time, or the test ends on the spot.",
                        "Sau cung điện là bếp thử nghiệm của thanh tra Grimsby. Cứ mỗi {0} giây lại thêm một biến cố, tối đa {1} cùng lúc. " +
                        "Phải đạt nửa mục tiêu khi hết nửa thời gian, nếu không bài thử kết thúc ngay lập tức.",
                        (int)RoadTuning.GauntletEvery, RoadTuning.GauntletMaxTwists);
            }
        }

        private static string ClearedText(int chapter)
        {
            switch (chapter)
            {
                case 1:
                    return Lang.T("Riverside Row gives you a standing ovation, mouths still full. Its restaurants get their stars back, " +
                        "and somebody paints your names on the bridge. Next stop: the Ember Hills.",
                        "Phố Ven Sông đứng dậy vỗ tay, miệng vẫn còn đầy thức ăn. Các nhà hàng ở đây lấy lại sao, " +
                        "và ai đó đã sơn tên các bạn lên cây cầu. Điểm dừng tiếp theo: Đồi Than Hồng.");
                case 2:
                    return Lang.T("The Inferno is out and the Ember Hills cheer through the smoke. A blacksmith forges you a new spatula as thanks. " +
                        "It is still slightly too hot to hold.",
                        "Lò Lửa đã tắt và Đồi Than Hồng reo hò trong khói. Một bác thợ rèn rèn tặng các bạn chiếc xẻng lật mới để cảm ơn. " +
                        "Nó vẫn còn hơi nóng, chưa cầm được.");
                case 3:
                    return Lang.T("The Blind Critic puts down the fork and, for the first time in recorded history, nods. " +
                        "Hushwood whispers your names with respect. Grimsby will hear about this.",
                        "Nhà Phê Bình Mù đặt nĩa xuống và, lần đầu tiên trong lịch sử, gật đầu. " +
                        "Rừng Lặng thì thầm tên các bạn đầy kính nể. Grimsby thế nào cũng nghe chuyện này.");
                case 4:
                    return Lang.T("The Famine is beaten and the Flats throw a feast with everything that's left. It is mostly soup. " +
                        "It is the best soup they have ever had.",
                        "Nạn Đói đã bị đánh bại và Đồng Bụi mở tiệc với tất cả những gì còn lại. Chủ yếu là súp. " +
                        "Đó là nồi súp ngon nhất họ từng được ăn.");
                case 5:
                    return Lang.T("Both banks of Twin Bridges agree on something at last: you two can cook. " +
                        "Now they are arguing about who gets to feed you first.",
                        "Hai bờ Cầu Song Sinh cuối cùng cũng đồng ý với nhau một điều: hai bạn nấu ăn giỏi thật. " +
                        "Giờ họ lại cãi nhau xem bên nào được mời các bạn ăn trước.");
                default:
                    return Lang.T("The test kitchen's lights flicker and Grimsby slowly takes off his glasses. \"Acceptable,\" he says, " +
                        "and it clearly hurts. Every restaurant in the kingdom gets its stars back.",
                        "Đèn trong bếp thử nghiệm chập chờn và Grimsby từ từ tháo kính. \"Tạm chấp nhận được,\" ông nói, " +
                        "và rõ ràng câu đó làm ông đau lắm. Mọi nhà hàng trong vương quốc đều lấy lại sao.");
            }
        }

        // ---- events -----------------------------------------------------------------------------

        /// <summary>What one choice of an Event does (applied by <see cref="ApplyEvent"/>).</summary>
        private sealed class Effect
        {
            public int Coins;              // + earned, - paid (refused when the team can't pay)
            public int Rep;                // Reputation; an event never takes the last point
            public int[] Seeds = new int[0];
            public int[] Produce = new int[0];   // Normal quality
            public int Consumable;
            public bool Relic;
            public int BetTwist;           // > 0: a bet on the next level with this twist...
            public int BetCoins;           // ...for this stake
        }

        private sealed class EventDef
        {
            public int Chapter;
            public Effect[] Choices;
        }

        private static Effect E()
        {
            return new Effect();
        }

        // Ids are saved (map nodes, the seen mask): only add at the end. 2-3 per chapter.
        private static readonly EventDef[] Events =
        {
            Def(1, Bet(Twist.RushHour, RoadTuning.EventBetCoins), E()),                                                         // 0 rival cook
            Def(1, Pay(40, Seeds(Crop.Herbs, Crop.Herbs, Crop.Tomatoes)), Seeds(Crop.Rice)),                                    // 1 seed swap
            Def(1, Rep(1), Coins(40)),                                                                                          // 2 lost traveller
            Def(2, Relic(60), Coins(35)),                                                                                       // 3 fire drill
            Def(2, Both(Coins(80), Rep(-1)), Pay(70, Seeds(Crop.Peppers, Crop.Peppers))),                                       // 4 pepper dare
            Def(3, Bet(Twist.BlindTickets, 70), Pay(50, Rep(1))),                                                               // 5 whispering waiter
            Def(3, Both(Produce(Crop.Mushrooms), Rep(-1)), Seeds(Crop.Mushrooms)),                                               // 6 mushroom ring
            Def(3, Item(Consumable.SharpKnives), Rep(1)),                                                                 // 7 quiet night
            Def(4, Pay(60, Both(Rep(1), Seeds(Crop.Rice))), Both(Coins(90), Rep(-1))),                                           // 8 empty market
            Def(4, Pay(90, Produce(Crop.Saffron)), Coins(40)),                                                                  // 9 smuggler
            Def(5, Bet(Twist.SplitDuties, 100), Coins(40)),                                                                     // 10 twins' wager
            Def(5, Pay(90, Item(Consumable.ExtraCrew)), Rep(-1)),                                                         // 11 toll bridge
            Def(5, Pay(100, Seeds(Crop.Saffron)), Seeds(Crop.Herbs, Crop.Mushrooms)),                                           // 12 wandering gardener
            Def(6, Relic(0), Rep(1)),                                                                                           // 13 inspector's notes
            Def(6, Bet(Twist.ShortFuse, 120), Pay(50, Rep(1))),                                                                 // 14 one last bet
        };

        private static EventDef Def(int chapter, Effect a, Effect b)
        {
            return new EventDef { Chapter = chapter, Choices = new[] { a, b } };
        }

        private static Effect Coins(int coins)
        {
            return new Effect { Coins = coins };
        }

        private static Effect Rep(int rep)
        {
            return new Effect { Rep = rep };
        }

        private static Effect Seeds(params Crop[] crops)
        {
            var effect = new Effect { Seeds = new int[crops.Length] };
            for (int i = 0; i < crops.Length; i++) effect.Seeds[i] = (int)crops[i];
            return effect;
        }

        private static Effect Produce(params Crop[] crops)
        {
            var effect = new Effect { Produce = new int[crops.Length] };
            for (int i = 0; i < crops.Length; i++) effect.Produce[i] = (int)crops[i];
            return effect;
        }

        private static Effect Item(Consumable item)
        {
            return new Effect { Consumable = (int)item };
        }

        private static Effect Relic(int price)
        {
            return new Effect { Relic = true, Coins = -price };
        }

        private static Effect Bet(Twist twist, int coins)
        {
            return new Effect { BetTwist = (int)twist, BetCoins = coins };
        }

        private static Effect Pay(int price, Effect effect)
        {
            effect.Coins -= price;
            return effect;
        }

        private static Effect Both(Effect a, Effect b)
        {
            return new Effect
            {
                Coins = a.Coins + b.Coins, Rep = a.Rep + b.Rep, Seeds = Join(a.Seeds, b.Seeds), Produce = Join(a.Produce, b.Produce),
                Consumable = a.Consumable != 0 ? a.Consumable : b.Consumable, Relic = a.Relic || b.Relic,
                BetTwist = a.BetTwist != 0 ? a.BetTwist : b.BetTwist, BetCoins = a.BetCoins + b.BetCoins,
            };
        }

        private static int[] Join(int[] a, int[] b)
        {
            var all = new int[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        internal static int EventCount
        {
            get { return Events.Length; }
        }

        /// <summary>The events of a chapter (1..6; Road+ chapters use the same ones).</summary>
        internal static List<int> EventsOfChapter(int chapter)
        {
            var ids = new List<int>();
            for (int i = 0; i < Events.Length; i++)
                if (Events[i].Chapter == chapter) ids.Add(i);
            return ids;
        }

        private static Effect EffectOf(int id, int choice)
        {
            if (id < 0 || id >= Events.Length || choice < 0 || choice >= Events[id].Choices.Length) return null;
            return Events[id].Choices[choice];
        }

        /// <summary>The team can take this choice now (it can pay what it costs).</summary>
        internal static bool EventChoiceAllowed(RoadSave save, int id, int choice)
        {
            Effect effect = EffectOf(id, choice);
            if (effect == null || save == null) return false;
            return effect.Coins >= 0 || save.profile.coins >= -effect.Coins;
        }

        /// <summary>
        /// Host: applies an Event choice to the save; what it gave or took is added to
        /// <paramref name="into"/> (coins, repDelta, seedsGained, harvested = produce).
        /// </summary>
        internal static void ApplyEvent(RoadSave save, int id, int choice, RoadResult into)
        {
            Effect effect = EffectOf(id, choice);
            if (effect == null || save == null) return;
            if (into == null) into = new RoadResult();
            if (!EventChoiceAllowed(save, id, choice))
            {
                Plugin.Log.LogInfo("Con đường đầu bếp: không đủ xu cho lựa chọn " + choice + " của sự kiện " + id + ".");
                return;
            }
            RoadProfile profile = save.profile;
            profile.coins = System.Math.Max(0, profile.coins + effect.Coins);
            into.coins += effect.Coins;
            if (effect.Rep != 0) into.repDelta += RoadFlow.ChangeRep(save, effect.Rep, 1);
            foreach (int crop in effect.Seeds)
            {
                profile.seeds.Add(crop);
                into.seedsGained.Add(crop);
            }
            foreach (int crop in effect.Produce)
            {
                RoadFlow.AddProduce(profile, (Crop)crop, Quality.Normal, 1);
                into.harvested.Add(RoadIds.Produce((Crop)crop, Quality.Normal));
            }
            if (effect.Consumable != 0) profile.consumables.Add(effect.Consumable);
            if (effect.Relic && !RoadFlow.GrantRelic(save))
            {
                // Relics full or none left: the team gets the money's worth instead.
                profile.coins += RoadTuning.EventBetCoins;
                into.coins += RoadTuning.EventBetCoins;
            }
            if (effect.BetTwist > 0) RoadFlow.ArmBet(save, effect.BetTwist, effect.BetCoins);
        }

        internal static string EventTitle(int id)
        {
            switch (id)
            {
                case 0: return Lang.T("The Rival Cook", "Đầu bếp đối thủ");
                case 1: return Lang.T("Seed Swap", "Đổi hạt giống");
                case 2: return Lang.T("A Lost Traveller", "Người lữ khách lạc đường");
                case 3: return Lang.T("Fire Drill", "Diễn tập chữa cháy");
                case 4: return Lang.T("The Pepper Dare", "Lời thách ăn ớt");
                case 5: return Lang.T("The Whispering Waiter", "Anh bồi bàn thì thầm");
                case 6: return Lang.T("The Mushroom Ring", "Vòng nấm");
                case 7: return Lang.T("A Quiet Night", "Một đêm yên tĩnh");
                case 8: return Lang.T("The Empty Market", "Phiên chợ trống");
                case 9: return Lang.T("The Smuggler", "Tay buôn lậu");
                case 10: return Lang.T("The Twins' Wager", "Vụ cá cược của cặp song sinh");
                case 11: return Lang.T("The Toll Bridge", "Cây cầu thu phí");
                case 12: return Lang.T("The Wandering Gardener", "Người làm vườn lang thang");
                case 13: return Lang.T("The Inspector's Notes", "Sổ tay của thanh tra");
                default: return Lang.T("One Last Bet", "Ván cược cuối cùng");
            }
        }

        internal static string EventText(int id)
        {
            switch (id)
            {
                case 0:
                    return Lang.F("A cook in a very tall hat leans on your counter. \"{0} coins says you two can't win your next kitchen with Rush hour on.\" " +
                        "His moustache is clearly betting against you too.",
                        "Một đầu bếp đội chiếc mũ cao ngất tựa vào quầy của các bạn. \"Cá {0} xu là hai người không thắng nổi bếp tiếp theo khi bật Giờ cao điểm.\" " +
                        "Bộ ria của anh ta rõ ràng cũng đặt cược chống lại các bạn.", RoadTuning.EventBetCoins);
                case 1:
                    return Lang.T("An old farmer by the road sells seeds out of a sock. He swears the sock is clean. " +
                        "He also has a fence that badly needs fixing.",
                        "Một bác nông dân bên đường bán hạt giống đựng trong chiếc tất. Bác thề chiếc tất sạch. " +
                        "Bác cũng có cái hàng rào đang rất cần người sửa.");
                case 2:
                    return Lang.T("A hungry traveller wanders into your kitchen asking for directions and, if it's no trouble, lunch. " +
                        "They look exhausted. They also look like they might be somebody important.",
                        "Một lữ khách đói meo lạc vào bếp của các bạn để hỏi đường và, nếu không phiền, xin bữa trưa. " +
                        "Trông họ mệt rã rời. Trông họ cũng có vẻ là một nhân vật quan trọng.");
                case 3:
                    return Lang.T("The Ember Hills fire brigade wants to run a drill in your kitchen. They'll teach you a trick or two, for a small fee. " +
                        "Or you could sell them lunch: they look hungry.",
                        "Đội cứu hỏa Đồi Than Hồng muốn diễn tập ngay trong bếp của các bạn. Họ sẽ chỉ cho vài mẹo, với một khoản phí nhỏ. " +
                        "Hoặc các bạn có thể bán cho họ bữa trưa: trông họ đói lắm.");
                case 4:
                    return Lang.T("A pepper merchant holds up a small, wrinkled, very red pod. \"Eat it whole and I'll pay you,\" she grins. " +
                        "\"Or buy some seeds like a sensible person.\"",
                        "Một cô bán ớt giơ lên trái ớt nhỏ, nhăn nheo và đỏ rực. \"Ăn nguyên trái là tôi trả tiền,\" cô cười. " +
                        "\"Hoặc mua ít hạt giống như người bình thường.\"");
                case 5:
                    return Lang.T("A waiter slides you a folded napkin. \"The critics are betting you can't cook blind,\" he whispers. " +
                        "\"I could put in a good word for you instead. For a price.\"",
                        "Một anh bồi bàn khẽ đẩy sang tờ khăn giấy gấp đôi. \"Đám phê bình đang cá là các bạn không nấu mù được,\" anh thì thầm. " +
                        "\"Hoặc tôi có thể nói tốt cho các bạn. Có giá cả đàng hoàng.\"");
                case 6:
                    return Lang.T("Deep in Hushwood you find a perfect ring of mushrooms. A sign beside it says \"Do not pick\" in very small letters. " +
                        "The trees seem to be listening.",
                        "Sâu trong Rừng Lặng, các bạn tìm thấy một vòng nấm tròn hoàn hảo. Tấm biển bên cạnh ghi \"Cấm hái\" bằng chữ rất nhỏ. " +
                        "Hàng cây dường như đang lắng nghe.");
                case 7:
                    return Lang.T("No orders, no critics, no fires. Just the two of you, a whetstone and a very comfortable sofa.",
                        "Không đơn, không phê bình, không đám cháy nào. Chỉ có hai bạn, một hòn đá mài và một chiếc sofa êm ơi là êm.");
                case 8:
                    return Lang.T("The village market has three onions and a lot of sad faces. You could feed everyone. " +
                        "Or you could sell at famine prices and feel bad about it later.",
                        "Phiên chợ làng chỉ còn ba củ hành và rất nhiều gương mặt buồn. Các bạn có thể nấu cho cả làng. " +
                        "Hoặc bán giá mùa đói rồi để sau hẵng thấy áy náy.");
                case 9:
                    return Lang.T("A man in a long coat opens it to show saffron. A lot of saffron. \"Fell off a cart,\" he says. " +
                        "A guard is strolling this way.",
                        "Một gã mặc áo khoác dài mở vạt áo ra: nghệ tây. Rất nhiều nghệ tây. \"Rơi từ xe hàng xuống đấy,\" gã nói. " +
                        "Một anh lính gác đang thong thả đi về phía này.");
                case 10:
                    return Lang.T("Twin chefs from opposite banks bet that you can't win your next kitchen with Split duties on. " +
                        "They couldn't agree on the stake, so they doubled it.",
                        "Hai đầu bếp sinh đôi từ hai bờ sông cá rằng các bạn không thắng nổi bếp tiếp theo khi bật Chia việc. " +
                        "Hai người không thống nhất được tiền cược, nên gấp đôi luôn.");
                case 11:
                    return Lang.T("The only bridge has a troll. He is a polite troll with a cash box. " +
                        "For a fee he will lend you his cousin for a shift, and the cousin is very good at chopping.",
                        "Cây cầu duy nhất có một gã khổng lồ canh. Gã khổng lồ lịch sự, kèm theo một hộp thu tiền. " +
                        "Trả phí thì gã cho mượn ông anh họ một ca làm, mà ông anh họ thái rau giỏi lắm.");
                case 12:
                    return Lang.T("A gardener pushing a wheelbarrow full of pots offers a trade: coins for something rare, " +
                        "or your recipes for something useful.",
                        "Một người làm vườn đẩy xe cút kít đầy chậu cây đề nghị trao đổi: xu lấy thứ gì đó hiếm, " +
                        "hoặc công thức nấu ăn lấy thứ gì đó hữu ích.");
                case 13:
                    return Lang.T("Grimsby's assistant \"forgets\" a notebook on your counter. It is full of notes on how his test kitchen works. " +
                        "She is very obviously not looking.",
                        "Cô trợ lý của Grimsby \"bỏ quên\" một cuốn sổ trên quầy của các bạn. Trong đó ghi đầy cách bếp thử nghiệm của ông ta vận hành. " +
                        "Cô ấy rõ ràng đang cố tình không nhìn.");
                default:
                    return Lang.T("Half the Capital's cooks are betting against you, and they want you to play your next kitchen with Short fuse on. " +
                        "The other half just want dinner.",
                        "Một nửa đầu bếp Kinh Thành đang cá các bạn thua, và họ muốn bếp tiếp theo phải bật Ngòi ngắn. " +
                        "Nửa còn lại chỉ muốn ăn tối.");
            }
        }

        /// <summary>The label of an Event choice (0 or 1).</summary>
        internal static string EventChoice(int id, int choice)
        {
            bool first = choice == 0;
            switch (id)
            {
                case 0: return first ? Lang.T("Take the bet", "Nhận cược") : Lang.T("Laugh it off", "Cười trừ cho qua");
                case 1: return first ? Lang.T("Buy a handful", "Mua một nắm") : Lang.T("Fix the fence", "Sửa hàng rào");
                case 2: return first ? Lang.T("Cook them a free meal", "Nấu tặng một bữa") : Lang.T("Charge the tourist price", "Tính giá khách du lịch");
                case 3: return first ? Lang.T("Join the drill", "Tham gia diễn tập") : Lang.T("Sell them lunch", "Bán cho họ bữa trưa");
                case 4: return first ? Lang.T("Eat the pepper", "Ăn trái ớt") : Lang.T("Buy pepper seeds", "Mua hạt ớt");
                case 5: return first ? Lang.T("Take the critics' bet", "Nhận cược với đám phê bình") : Lang.T("Pay for a good word", "Trả tiền nhờ nói tốt");
                case 6: return first ? Lang.T("Pick them anyway", "Cứ hái thôi") : Lang.T("Take a cutting for the farm", "Lấy một nhánh về trồng");
                case 7: return first ? Lang.T("Sharpen the knives", "Mài dao") : Lang.T("Sleep in", "Ngủ nướng");
                case 8: return first ? Lang.T("Feed the village", "Nấu cho cả làng") : Lang.T("Sell at famine prices", "Bán giá mùa đói");
                case 9: return first ? Lang.T("Buy from the smuggler", "Mua của tay buôn lậu") : Lang.T("Call the guard", "Gọi lính gác");
                case 10: return first ? Lang.T("Take the bet", "Nhận cược") : Lang.T("Cook for both banks", "Nấu cho cả hai bờ");
                case 11: return first ? Lang.T("Hire the cousin", "Thuê ông anh họ") : Lang.T("Wade across the river", "Lội qua sông");
                case 12: return first ? Lang.T("Buy a saffron bulb", "Mua củ nghệ tây") : Lang.T("Swap recipes", "Trao đổi công thức");
                case 13: return first ? Lang.T("Read the notes", "Đọc sổ tay") : Lang.T("Hand it back", "Trả lại");
                default: return first ? Lang.T("Take the bet", "Nhận cược") : Lang.T("Cook dinner for everyone", "Nấu bữa tối cho mọi người");
            }
        }

        /// <summary>What an Event choice will do, in one line (prices and numbers from the event table).</summary>
        internal static string EventChoiceHint(int id, int choice)
        {
            Effect effect = EffectOf(id, choice);
            if (effect == null) return "";
            int paid = -effect.Coins, earned = effect.Coins;
            bool first = choice == 0;
            switch (id)
            {
                case 0:
                    return first ? Lang.F("Your next level gets Rush hour. Win it: +{0} coins. Lose it: -{0} coins.",
                            "Màn tiếp theo bị thêm Giờ cao điểm. Thắng: +{0} xu. Thua: -{0} xu.", effect.BetCoins)
                        : Lang.T("Nothing happens.", "Không có gì xảy ra.");
                case 1:
                    return first ? Lang.F("-{0} coins: 2 Herbs seeds and 1 Tomatoes seed.", "-{0} xu: 2 hạt rau thơm và 1 hạt cà chua.", paid)
                        : Lang.T("Free: 1 Rice seed.", "Miễn phí: 1 hạt lúa.");
                case 2:
                    return first ? Lang.T("+1 Reputation.", "+1 Danh tiếng.")
                        : Lang.F("+{0} coins.", "+{0} xu.", earned);
                case 3:
                    return first ? Lang.F("-{0} coins: a random relic for this chapter.", "-{0} xu: một bảo vật ngẫu nhiên cho chương này.", paid)
                        : Lang.F("+{0} coins.", "+{0} xu.", earned);
                case 4:
                    return first ? Lang.F("+{0} coins, -1 Reputation (you cry in front of customers).",
                            "+{0} xu, -1 Danh tiếng (các bạn khóc ngay trước mặt khách).", earned)
                        : Lang.F("-{0} coins: 2 Peppers seeds.", "-{0} xu: 2 hạt ớt.", paid);
                case 5:
                    return first ? Lang.F("Your next level gets Blind tickets. Win it: +{0} coins. Lose it: -{0} coins.",
                            "Màn tiếp theo bị thêm Phiếu mù. Thắng: +{0} xu. Thua: -{0} xu.", effect.BetCoins)
                        : Lang.F("-{0} coins, +1 Reputation.", "-{0} xu, +1 Danh tiếng.", paid);
                case 6:
                    return first ? Lang.T("1 Mushrooms produce, -1 Reputation (the forest remembers).", "1 nấm thu hoạch, -1 Danh tiếng (khu rừng nhớ mặt các bạn).")
                        : Lang.T("1 Mushrooms seed.", "1 hạt nấm.");
                case 7:
                    return first ? Lang.T("1 Sharpened knives (use it before a level).", "1 Dao bén (dùng trước một màn).")
                        : Lang.T("+1 Reputation.", "+1 Danh tiếng.");
                case 8:
                    return first ? Lang.F("-{0} coins: +1 Reputation and 1 Rice seed.", "-{0} xu: +1 Danh tiếng và 1 hạt lúa.", paid)
                        : Lang.F("+{0} coins, -1 Reputation.", "+{0} xu, -1 Danh tiếng.", earned);
                case 9:
                    return first ? Lang.F("-{0} coins: 1 Saffron produce.", "-{0} xu: 1 nghệ tây thu hoạch.", paid)
                        : Lang.F("+{0} coins reward.", "Thưởng +{0} xu.", earned);
                case 10:
                    return first ? Lang.F("Your next level gets Split duties. Win it: +{0} coins. Lose it: -{0} coins.",
                            "Màn tiếp theo bị thêm Chia việc. Thắng: +{0} xu. Thua: -{0} xu.", effect.BetCoins)
                        : Lang.F("+{0} coins.", "+{0} xu.", earned);
                case 11:
                    return first ? Lang.F("-{0} coins: 1 Extra crew (removes a twist from a level).", "-{0} xu: 1 Thêm phụ bếp (bỏ một biến cố khỏi một màn).", paid)
                        : Lang.T("Free, but -1 Reputation (you arrive soaked).", "Miễn phí, nhưng -1 Danh tiếng (các bạn đến nơi ướt sũng).");
                case 12:
                    return first ? Lang.F("-{0} coins: 1 Saffron seed.", "-{0} xu: 1 hạt nghệ tây.", paid)
                        : Lang.T("1 Herbs seed and 1 Mushrooms seed.", "1 hạt rau thơm và 1 hạt nấm.");
                case 13:
                    return first ? Lang.T("A random relic for this chapter.", "Một bảo vật ngẫu nhiên cho chương này.")
                        : Lang.T("+1 Reputation.", "+1 Danh tiếng.");
                default:
                    return first ? Lang.F("Your next level gets Short fuse. Win it: +{0} coins. Lose it: -{0} coins.",
                            "Màn tiếp theo bị thêm Ngòi ngắn. Thắng: +{0} xu. Thua: -{0} xu.", effect.BetCoins)
                        : Lang.F("-{0} coins, +1 Reputation.", "-{0} xu, +1 Danh tiếng.", paid);
            }
        }
    }
}
