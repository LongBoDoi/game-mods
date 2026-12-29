using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ModUpdater
{
    /// <summary>
    /// What each release changed, in words for players, one picture each. <see cref="UpdateDialog"/>
    /// shows them once an update is installed. Release.ps1 asks for at least one row per release
    /// and takes out all but the last 5 releases, with their pictures and Chinese.
    ///
    /// To add one: a row at the top of <see cref="All"/> with the coming release's version, the mod's
    /// key in <see cref="Catalog"/>, one or two short sentences on what the player sees or can do now,
    /// and News\&lt;picture&gt;.jpg, 640x360, taken in the game (null: no picture). Then
    /// Overcooked2\tools\langtable.py sync ModUpdater, and fill in the Chinese.
    /// </summary>
    internal static class News
    {
        internal sealed class Change
        {
            internal readonly string Release, Mod, Picture, Text;

            internal Change(string release, string mod, string picture, string text)
            {
                Release = release;
                Mod = mod;
                Picture = picture;
                Text = text;
            }
        }

        private static Change[] All()
        {
            return new[]
            {
                new Change("5.7.24", "CustomLevels", "lantern-trench", Lang.T(
                    "New level: Lantern Trench, the deck of a research station in the deep sea, among fire-spitting vents and glowing gardens. A submarine goes round it, and there are 96 new dishes, from diving helmet pie to anglerfish ramen. It's in More Levels, in the set Kingdom of the Deep. Everyone in the room needs this version.",
                    "Màn mới: Vực Đèn Lồng (Lantern Trench), sàn một trạm nghiên cứu dưới biển sâu, giữa những miệng phun lửa và khu vườn phát sáng. Có tàu ngầm chạy quanh bếp và 96 món mới, từ bánh nướng mũ thợ lặn đến mì ramen cá cần câu. Màn này nằm trong Thêm màn chơi (More Levels), bộ Vương quốc biển sâu (Kingdom of the Deep). Cả phòng đều cần phiên bản này.")),
                new Change("5.7.24", "CustomLevels", "lantern-festival", Lang.T(
                    "New level: Lantern Festival, a kitchen at the bottom of the deep sea on the night of a festival of lights. A giant lotus opens on the stage right beside you, a lantern dragon flies round the kitchen, and all 100 dishes glow, from a candle cake to a red lantern bun. It's in More Levels, in the set Kingdom of the Deep. Everyone in the room needs this version.",
                    "Màn mới: Hội Hoa Đăng (Lantern Festival), căn bếp dưới đáy biển sâu trong đêm hội hoa đăng. Đóa sen khổng lồ nở trên sân khấu ngay cạnh bếp, rồng đèn lồng lượn quanh bếp, và cả 100 món đều phát sáng, từ bánh kem cắm nến đến bánh bao đèn lồng đỏ. Màn này nằm trong Thêm màn chơi (More Levels), bộ Vương quốc biển sâu (Kingdom of the Deep). Cả phòng đều cần phiên bản này.")),
                new Change("5.7.24", "ChefBots", "bot-layouts", Lang.T(
                    "Bot chefs now cook in kitchens that change during the round: floors that sink, turn or drift apart, counters that slide, bridges and gates moved by buttons. They look ahead, wait at the edge and get off in time. They also use backpacks and guillotines, and put wood on campfires.",
                    "Đầu bếp máy giờ nấu được ở những bếp thay đổi giữa màn: sàn chìm, xoay hay trôi ra xa, quầy trượt qua lại, cầu và cổng đóng mở bằng nút. Chúng biết tính trước, chờ ở mép sàn và rời đi kịp lúc. Chúng còn biết dùng ba lô, máy chém để cắt đồ và thêm củi vào lửa trại.")),
                new Change("5.7.24", "ChefBots", null, Lang.T(
                    "Every player on one PC can now hand their chef to a bot with their own emote button, in the pause menu or on the CHOOSE YOUR SPOT screen. The bot plays until you press any key or the level ends. Two players sharing a keyboard each use their own half on that screen.",
                    "Mỗi người chơi chung máy giờ đều giao được đầu bếp của mình cho máy bằng nút biểu cảm của mình, trong menu tạm dừng hoặc ở màn hình CHỌN CHỖ ĐỨNG. Máy chơi thay đến khi bạn bấm phím bất kỳ hoặc hết màn. Hai người chung bàn phím thì mỗi người dùng nửa bàn phím của mình ở màn hình đó.")),
                new Change("5.7.24", "UIFixes", null, Lang.T(
                    "UI Fixes: the pictures of what is in a pot, pan or mixer are bigger now and fill that pot's place.",
                    "UI Fixes: hình nguyên liệu trong nồi, chảo, máy trộn giờ to hơn, phủ vừa đúng chỗ của nồi đó.")),
                new Change("5.7.24", "ModUpdater", null, Lang.T(
                    "Chef Cam and Last Frontier are no longer part of this collection. This update has removed them from your game.",
                    "Chef Cam và Last Frontier không còn trong bộ mod này. Bản cập nhật đã gỡ hai mod đó khỏi game của bạn.")),
                new Change("5.7.24", "CustomLevels", null, Lang.T(
                    "More mixers: in all our own levels, each area now has as many mixers as ovens, pans, fryers and steamers that wait for mixed food. Some ingredient crates and stations moved to make room. Everyone in the room needs this version.",
                    "Thêm máy trộn: trong tất cả các màn của chúng tôi, mỗi khu giờ có số máy trộn bằng số lò nướng, chảo, nồi chiên và nồi hấp cần nguyên liệu đã trộn. Một số thùng nguyên liệu và dụng cụ được dời chỗ để có đủ chỗ. Cả phòng đều cần phiên bản này.")),
                new Change("5.7.24", "CustomLevels", null, Lang.T(
                    "In the Markets of Vietnam and Turtleback Reef, cookers of the same kind now all take the same food. Each dish still has its crates and cookers close together, but you can also cook it with ingredients and cookers from other parts of the kitchen.",
                    "Ở bộ Chợ Việt Nam (Markets of Vietnam) và Rạn san hô Lưng Rùa (Turtleback Reef), các dụng cụ nấu cùng loại giờ đều nhận nguyên liệu như nhau. Mỗi món vẫn có thùng nguyên liệu và bếp ở gần nhau, nhưng bạn cũng có thể nấu bằng nguyên liệu và bếp ở khu khác.")),
                new Change("5.7.23", "CustomLevels", "turtleback-reef", Lang.T(
                    "New level set: Kingdom of the Deep. Its first kitchen, Turtleback Reef, stands on the shell of a giant sea turtle over a coral reef, with a whale shark passing below. All 100 dishes look like something from the sea, from octopus sausages to a whale cake. It's in More Levels.",
                    "Bộ màn mới: Vương quốc biển sâu (Kingdom of the Deep). Bếp đầu tiên, Rạn san hô Lưng Rùa (Turtleback Reef), nằm trên mai một con rùa biển khổng lồ giữa rạn san hô, có cá nhám voi bơi ngang bên dưới. Cả 100 món đều được tạo hình theo chủ đề biển, từ xúc xích bạch tuộc đến bánh cá voi. Có trong Thêm màn chơi (More Levels).")),
                new Change("5.7.23", "LevelBrowser", null, Lang.T(
                    "In some community levels, a few dishes couldn't be put together on the plate. Now buns take all the fillings the level's dishes need, such as pineapple and a second patty in the level Fly, and a plate with vegetables on it can pick up cooked meat from the pan. Everyone in the room needs this version.",
                    "Ở vài màn cộng đồng, có món không ghép được ngay trên đĩa. Giờ bánh mì kẹp nhận đủ nhân mà các món của màn cần, như dứa và miếng thịt thứ hai ở màn Fly, và đĩa đang có rau vẫn lấy được thịt chín trong chảo. Cả phòng đều cần phiên bản này.")),
                new Change("5.7.22", "CustomLevels", "train-street", Lang.T(
                    "New level: Train Street Market, a square in Hanoi's old quarter. The guests sit in the middle of the kitchen, a train passes right beside it, and there are 100 dishes, from pho to moon cakes. It's in More Levels, in the set Markets of Vietnam.",
                    "Màn mới: Chợ Phố Đường Tàu (Train Street Market), giữa phố cổ Hà Nội. Khách ngồi ngay giữa bếp, tàu hỏa chạy sát bên, và có 100 món, từ phở đến bánh trung thu. Màn này nằm trong Thêm màn chơi (More Levels), bộ Chợ Việt Nam (Markets of Vietnam).")),
                new Change("5.7.22", "UIFixes", "ui-pots", Lang.T(
                    "New mod: UI Fixes. What is in a pot, pan or mixer, and its cooking bar, now show on that pot, not over the crates and pots around it (left: before, right: now).",
                    "Mod mới: UI Fixes. Nguyên liệu trong nồi, chảo, máy trộn và thanh nấu giờ hiện ngay trên nồi đó, không che thùng đồ và các nồi xung quanh (trái: trước đây, phải: bây giờ).")),
                new Change("5.7.22", "UIFixes", "ui-hud", Lang.T(
                    "UI Fixes also moves the kitchen's camera a little, so the orders, coins and clock hide no crate, counter or cooker. Each of the two fixes has its own switch in MOD Settings.",
                    "UI Fixes còn dời camera một chút để đơn món, tiền và đồng hồ không che thùng đồ, quầy hay bếp nấu. Trong MOD Settings, mỗi phần có công tắc riêng.")),
                new Change("5.7.22", "ChefBots", "bot-halls", Lang.T(
                    "Bot chefs now manage kitchens split by walls, belts or gaps: they cook on each side and pass or throw food across. They also use bellows, water guns and the big hotpot. Levels made for a set number of players now work with bots from the CHOOSE YOUR SPOT screen.",
                    "Đầu bếp máy giờ nấu được ở những bếp bị tường, băng chuyền hay khoảng trống chia cắt: mỗi bên tự nấu, rồi chuyền hoặc ném đồ sang. Chúng còn biết dùng ống bễ, súng nước và nồi lẩu lớn. Màn chỉ dành cho đủ số người giờ chơi được với đầu bếp máy thêm ở màn hình CHỌN CHỖ ĐỨNG.")),
                new Change("5.7.22", "CustomLevels", null, Lang.T(
                    "Stars are easier to reach in Floating Market and Highland Market: four stars now ask for a bit less than a team of bot chefs as big as yours would score.",
                    "Chợ nổi (Floating Market) và Chợ vùng cao (Highland Market) giờ dễ lấy sao hơn: mốc bốn sao thấp hơn một chút so với điểm của một đội đầu bếp máy đông bằng đội của bạn.")),
                new Change("5.7.22", "CustomLevels", "barbecue", Lang.T(
                    "Highland Market's skewers now cook on real barbecues. Keep the coals hot with the bellows, or the skewers take three times as long.",
                    "Ở Chợ vùng cao (Highland Market), món xiên giờ nướng trên bếp than thật. Cầm ống bễ thổi cho than luôn hồng, không thì nướng lâu gấp ba.")),
                new Change("5.7.22", "ChefBots", null, Lang.T(
                    "Online, bot chefs now look the same on every screen: their own chef, hat and name, no longer a copy of the host. Dashing chefs leave their trail of puffs on every screen too. Everyone in the room needs this version.",
                    "Khi chơi online, đầu bếp máy giờ trông giống nhau trên mọi máy: có hình, mũ và tên riêng, không còn là bản sao của chủ phòng. Đầu bếp lướt đi cũng để lại vệt khói trên mọi máy. Cả phòng đều cần bản này.")),
                new Change("5.7.22", "ChefSkills", "pocket", Lang.T(
                    "The skills POCKET and PACK MULE now show pictures of the food you carry instead of its English name.",
                    "Kỹ năng TÚI ÁO và THỒ HÀNG giờ hiện hình nguyên liệu bạn đang mang thay cho tên tiếng Anh.")),
                new Change("5.7.22", "TiengViet", null, Lang.T(
                    "Searching for a level now finds it by the name on your screen, in any of the four languages. More names and messages of other mods are translated, such as hats and bot chefs.",
                    "Tìm màn chơi giờ ra được theo đúng tên hiện trên màn hình, ở cả bốn ngôn ngữ. Thêm nhiều tên và thông báo của các mod khác đã được dịch, như tên mũ và đầu bếp máy.")),
                new Change("5.7.21", "CustomLevels", "highland-market", Lang.T(
                    "New level: Highland Market, a village yard with two carp ponds among rice terraces, and 100 dishes, grilled skewers among them. It shares a set with Floating Market in More Levels: Markets of Vietnam.",
                    "Màn mới: Chợ vùng cao (Highland Market), sân làng có hai ao cá chép giữa ruộng bậc thang, 100 món, có cả món xiên nướng. Màn này chung bộ với Chợ nổi (Floating Market) trong Thêm màn chơi (More Levels): Chợ Việt Nam (Markets of Vietnam).")),
                new Change("5.7.21", "CustomLevels", "market-halves", Lang.T(
                    "Floating Market is rearranged: each dish has all its crates and cookers together in one part of the kitchen. The two halves mirror each other, with equally much to cook on both sides. Some recipes have changed.",
                    "Chợ nổi (Floating Market) được sắp xếp lại: thùng nguyên liệu và bếp nấu của mỗi món nằm gọn ở một góc. Hai nửa bếp đối xứng nhau, mỗi bên nấu nhiều như nhau. Một số công thức đã đổi.")),
                new Change("5.7.21", "CustomLevels", "market-inside", Lang.T(
                    "In Floating Market you now see each dish while it cooks: its own look inside the pot, pan, fryer or blender.",
                    "Ở Chợ nổi (Floating Market), giờ bạn thấy từng món khi đang nấu: mỗi món có hình riêng trong nồi, chảo, nồi chiên hay máy xay.")),
                new Change("5.7.21", "ChefBots", "bot-chefs", Lang.T(
                    "Bot chefs are much faster: they dash most of the way, throw food straight into pots and pans, and serve about twice as many dishes in Floating Market as before. They can make every dish of both markets, drinks included.",
                    "Đầu bếp máy nhanh hơn hẳn: lướt gần suốt đường đi, ném thẳng đồ ăn vào nồi, chảo, và ở Chợ nổi (Floating Market) làm được khoảng gấp đôi số món so với trước. Món nào của hai khu chợ cũng nấu được, kể cả đồ uống.")),
                new Change("5.7.21", "EmoteSync", "emotes", Lang.T(
                    "Emote Sync works with Arcade MOD 2.1.2 again, and other players' emotes show at once instead of seconds late. Everyone in the room needs this version, the host above all.",
                    "Emote Sync lại chạy được với Arcade MOD 2.1.2, và biểu cảm của người khác hiện ra ngay thay vì trễ vài giây. Cả phòng đều cần bản này, nhất là chủ phòng.")),
                new Change("5.7.21", "TiengViet", "languages", Lang.T(
                    "The other mods you have installed now follow the language you pick too: English, Vietnamese, Simplified or Traditional Chinese. Arcade MOD 2.1.2 and MOD Settings 1.4.1 show Vietnamese again.",
                    "Các mod khác bạn đã cài giờ cũng theo ngôn ngữ bạn chọn: tiếng Anh, tiếng Việt, tiếng Trung giản thể hay phồn thể. Arcade MOD 2.1.2 và MOD Settings 1.4.1 lại hiện tiếng Việt.")),
                new Change("5.7.21", "TiengViet", "vietnamese", Lang.T(
                    "The Vietnamese of the game and of these mods reads more naturally, and about 60 Chinese texts are corrected. A font error that kept the HUD editor from opening in Vietnamese is fixed.",
                    "Tiếng Việt của game và các mod này đọc tự nhiên hơn, và khoảng 60 câu tiếng Trung được sửa lại. Đã sửa lỗi phông chữ khiến phần chỉnh HUD không mở được khi dùng tiếng Việt.")),
                new Change("5.7.21", "ModUpdater", null, Lang.T(
                    "This window is new too: after each update it shows what changed.",
                    "Cửa sổ này cũng mới: sau mỗi lần cập nhật, nó cho bạn xem có gì thay đổi.")),
            };
        }

        /// <summary>What changed after release <paramref name="from"/> up to <paramref name="to"/>,
        /// newest first. An unknown <paramref name="from"/> (the updater before 3.2 didn't note it)
        /// gives the newest release's changes only.</summary>
        internal static List<Change> Between(string from, string to)
        {
            Version last = Parse(to), first = Parse(from);
            var found = new List<Change>();
            foreach (Change change in All())
            {
                Version release = Parse(change.Release);
                if (last == null || release > last) continue;
                if (first == null ? found.Count == 0 || found[0].Release == change.Release : release > first) found.Add(change);
            }
            return found;
        }

        private static Version Parse(string text)
        {
            try { return new Version(text); }
            catch (Exception) { return null; }   // "" or "unknown"; .NET 3.5 has no TryParse
        }

        /// <summary>The picture News\<paramref name="name"/>.jpg built into the DLL, or null. The caller destroys it.</summary>
        internal static Texture2D Picture(string name)
        {
            using (Stream stream = typeof(News).Assembly.GetManifestResourceStream("ModUpdater.news." + name + ".jpg"))
            {
                if (stream == null) return null;
                var data = new byte[stream.Length];
                stream.Read(data, 0, data.Length);   // a resource is in memory: one read gives all of it
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
                if (ImageConversion.LoadImage(texture, data, true)) return texture;
                UnityEngine.Object.Destroy(texture);
                return null;
            }
        }
    }
}
