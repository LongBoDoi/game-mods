using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace GraphicsPlus
{
    internal enum AntiAliasingMode { Game, Off, Fxaa, Msaa2x, Msaa4x, Msaa8x, Taa }
    internal enum ShadowMode { Game, Off, Hard, Soft }
    internal enum ShadowRes { Game, Low, Medium, High, VeryHigh, Ultra }
    internal enum ShadowCascadeMode { Game, One, Two, Four }
    internal enum AnisoMode { Game, Off, X2, X4, X8, X16 }
    internal enum AoQuality { Low, Medium, High }
    internal enum MiniatureMode { Off, Light, Strong }
    internal enum OutlineMode { Off, Thin, Bold }

    /// <summary>Read by name by MOD Settings (OC2ModSettings) and the Configuration Manager.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public string Description;
        public int? Order;
        public int? CategoryOrder;
        public Func<object, string> ObjToStr;
    }

    /// <summary>
    /// Every setting, bound to BepInEx\config\com.manhl.overcooked2.graphicsplus.cfg. MOD Settings
    /// lists them on its own; their names and descriptions are rewritten in the language in use
    /// (see <see cref="Rename"/>), so the page follows TiengViet's choice. Changes apply at once:
    /// everything reads these values each frame.
    /// </summary>
    internal static class Settings
    {
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<QualityPreset> Preset;

        internal static ConfigEntry<MiniatureMode> Miniature;
        internal static ConfigEntry<bool> KitchenLights;
        internal static ConfigEntry<float> KitchenLightStrength;
        internal static ConfigEntry<bool> FilmLook;
        internal static ConfigEntry<bool> HeatHaze;
        internal static ConfigEntry<OutlineMode> Outlines;
        internal static ConfigEntry<bool> RichMaterials;
        internal static ConfigEntry<bool> LiveLamps;
        internal static ConfigEntry<float> FloorReflections;
        internal static ConfigEntry<float> LightShafts;
        internal static ConfigEntry<bool> BetterAO;

        internal static ConfigEntry<float> RenderScale;
        internal static ConfigEntry<AntiAliasingMode> AntiAliasing;

        internal static ConfigEntry<ShadowMode> Shadows;
        internal static ConfigEntry<ShadowRes> ShadowResolution;
        internal static ConfigEntry<ShadowCascadeMode> ShadowCascades;
        internal static ConfigEntry<float> ShadowDistance;
        internal static ConfigEntry<bool> AmbientOcclusion;
        internal static ConfigEntry<float> AoIntensity;
        internal static ConfigEntry<float> AoRadius;
        internal static ConfigEntry<AoQuality> AoSamples;
        internal static ConfigEntry<int> PixelLights;

        internal static ConfigEntry<AnisoMode> Anisotropic;
        internal static ConfigEntry<float> LodBias;
        internal static ConfigEntry<bool> FullResTextures;

        internal static ConfigEntry<bool> Bloom;
        internal static ConfigEntry<float> BloomIntensity;
        internal static ConfigEntry<float> BloomThreshold;
        internal static ConfigEntry<bool> Vignette;
        internal static ConfigEntry<float> Saturation;
        internal static ConfigEntry<float> Contrast;
        internal static ConfigEntry<float> Brightness;

        /// <summary>Every entry, in the order the menus and MOD Settings list them.</summary>
        internal static readonly List<Row> Rows = new List<Row>();

        internal sealed class Row
        {
            internal ConfigEntryBase Entry;
            internal ConfigurationManagerAttributes Names;
            internal string NameEn;
            internal string NameVi;
            internal string DescEn;
            internal string DescVi;
        }

        private static string namedIn;

        /// <summary>The mod is switched on (the master switch).</summary>
        internal static bool Active { get { return Enabled != null && Enabled.Value; } }

        /// <summary>MSAA samples the chosen anti-aliasing asks for (1 = none).</summary>
        internal static int MsaaSamples
        {
            get
            {
                switch (AntiAliasing.Value)
                {
                    case AntiAliasingMode.Msaa2x: return 2;
                    case AntiAliasingMode.Msaa4x: return 4;
                    case AntiAliasingMode.Msaa8x: return 8;
                    default: return 1;
                }
            }
        }

        internal static void Bind(ConfigFile config)
        {
            int order = 1000;

            Enabled = Add(config, Lang.Key("General", "Chung"), "Enabled", true, null, order--,
                Lang.En("Graphics Plus on"), "Bật Graphics Plus",
                Lang.En("Switches every improvement on or off at once, to compare with the game's own look."),
                "Bật hoặc tắt mọi cải thiện cùng lúc, để so với hình gốc của game.");
            Preset = Add(config, Lang.Key("General", "Chung"), "Quality", QualityPreset.FollowGame, null, order--,
                Lang.En("Quality"), "Chất lượng",
                Lang.En("What sets the image, lighting and texture settings below. Game's Quality: a preset for each level of the game's own Quality option (Settings → Game Settings). Highest: the game's top level and the highest settings. Custom: they stay as you set them; changing any of them makes this Custom."),
                "Cái quyết định các cài đặt hình ảnh, ánh sáng và kết cấu bên dưới. Theo Chất lượng của game: mỗi mức trong tùy chọn Chất lượng của game (Cài đặt → Game Settings) có một bộ cài đặt sẵn. Cao nhất: mức cao nhất của game và các cài đặt cao nhất. Tùy chỉnh: giữ nguyên như bạn chỉnh; đổi bất kỳ cài đặt nào trong số đó sẽ chuyển sang Tùy chỉnh.");

            RenderScale = Add(config, Lang.Key("Image", "Hình ảnh"), "RenderScale", 1.5f, new AcceptableValueRange<float>(1f, 3f), order--,
                Lang.En("Render scale (supersampling)"), "Độ phân giải dựng (siêu lấy mẫu)",
                Lang.En("Draws the kitchen at this many times your screen resolution, then shrinks it to fit. The biggest single improvement: edges and thin details stop shimmering. 1 = off, 2 = sharpest per cost (4x the pixels, so it needs the most graphics card). The menus and on-screen icons are not affected."),
                "Vẽ nhà bếp ở độ phân giải gấp chừng này lần màn hình rồi thu nhỏ lại. Cải thiện lớn nhất: viền và chi tiết mảnh hết răng cưa, hết nhấp nháy. 1 = tắt, 2 = nét nhất so với chi phí (gấp 4 lần số điểm ảnh, nên tốn card đồ họa nhất). Menu và biểu tượng trên màn hình không bị ảnh hưởng.");
            AntiAliasing = Add(config, Lang.Key("Image", "Hình ảnh"), "AntiAliasing", AntiAliasingMode.Msaa4x, null, order--,
                Lang.En("Anti-aliasing"), "Khử răng cưa",
                Lang.En("How edges are smoothed. MSAA: clean, sharp edges on every object (4x recommended). TAA: smooths everything including textures, slightly soft, can leave faint trails behind fast chefs. FXAA: cheap, slightly blurry; it is what the game uses (Game)."),
                "Cách làm mịn viền. MSAA: viền sạch, sắc trên mọi vật (nên dùng 4x). TAA: mịn cả bề mặt, hơi mềm, có thể để lại vệt mờ sau đầu bếp chạy nhanh. FXAA: nhẹ, hơi nhòe; game dùng loại này (Game).");

            FullResTextures = Add(config, Lang.Key("Textures", "Kết cấu"), "FullResTextures", true, null, order--,
                Lang.En("Full-resolution textures"), "Kết cấu độ phân giải đầy đủ",
                Lang.En("Always loads textures at full size, whatever the game's Quality setting."),
                "Luôn dùng kết cấu ở kích thước đầy đủ, bất kể cài đặt Chất lượng của game.");
            Anisotropic = Add(config, Lang.Key("Textures", "Kết cấu"), "Anisotropic", AnisoMode.X16, null, order--,
                Lang.En("Anisotropic filtering"), "Lọc dị hướng",
                Lang.En("Keeps floors and counters seen at an angle sharp instead of blurry."),
                "Giữ sàn và mặt quầy nhìn nghiêng được nét thay vì bị nhòe.");
            LodBias = Add(config, Lang.Key("Textures", "Kết cấu"), "LodBias", 2f, new AcceptableValueRange<float>(0f, 4f), order--,
                Lang.En("Detail distance (LOD bias)"), "Khoảng cách chi tiết (LOD)",
                Lang.En("Higher keeps the detailed version of objects further away. 0 = the game's Quality setting."),
                "Cao hơn thì đồ vật ở xa vẫn giữ bản chi tiết. 0 = theo cài đặt Chất lượng của game.");

            Shadows = Add(config, Lang.Key("Lighting", "Ánh sáng"), "Shadows", ShadowMode.Soft, null, order--,
                Lang.En("Shadows"), "Bóng đổ",
                Lang.En("Shadows cast by the kitchen's lights. Soft: smooth edges. Hard: crisp edges. Game: whatever the game's Quality setting gives (none on the lower ones)."),
                "Bóng do đèn trong bếp đổ ra. Mềm: viền mượt. Cứng: viền sắc. Game: theo cài đặt Chất lượng của game (các mức thấp không có bóng).");
            ShadowResolution = Add(config, Lang.Key("Lighting", "Ánh sáng"), "ShadowResolution", ShadowRes.VeryHigh, null, order--,
                Lang.En("Shadow resolution"), "Độ phân giải bóng",
                Lang.En("Sharpness of shadow edges. Ultra uses an 8192 shadow map for the sun or main light."),
                "Độ nét của viền bóng. Siêu cao dùng bản đồ bóng 8192 cho mặt trời hoặc đèn chính.");
            ShadowCascades = Add(config, Lang.Key("Lighting", "Ánh sáng"), "ShadowCascades", ShadowCascadeMode.Two, null, order--,
                Lang.En("Shadow cascades"), "Số tầng bóng",
                Lang.En("Splits the sun's shadows into 2 or 4 bands by distance, so the ones near the camera are sharper."),
                "Chia bóng của mặt trời thành 2 hoặc 4 tầng theo khoảng cách, để bóng gần máy quay nét hơn.");
            ShadowDistance = Add(config, Lang.Key("Lighting", "Ánh sáng"), "ShadowDistance", 0f, new AcceptableValueRange<float>(0f, 150f), order--,
                Lang.En("Shadow distance"), "Khoảng cách bóng",
                Lang.En("How far from the camera shadows are drawn, in metres. 0 = what each level asks for. Raise it if shadows fade out at the far end of a kitchen; lower is sharper."),
                "Bóng được vẽ xa máy quay tới đâu, tính bằng mét. 0 = theo từng màn. Tăng lên nếu bóng biến mất ở cuối bếp; càng thấp bóng càng nét.");

            AmbientOcclusion = Add(config, Lang.Key("Lighting", "Ánh sáng"), "AmbientOcclusion", true, null, order--,
                Lang.En("Ambient occlusion"), "Che khuất môi trường (AO)",
                Lang.En("Soft contact shadows in corners and under objects, so counters, pots and chefs look grounded instead of floating."),
                "Bóng tiếp xúc mềm ở góc và dưới đồ vật, để quầy, nồi và đầu bếp trông đặt chắc trên sàn thay vì lơ lửng.");
            BetterAO = Add(config, Lang.Key("Lighting", "Ánh sáng"), "BetterAO", true, null, order--,
                Lang.En("Better ambient occlusion"), "Che khuất môi trường tốt hơn",
                Lang.En("Graphics Plus's own ambient occlusion instead of the game's: measured in metres and following the shape of surfaces, so corners and the ground under chefs and pans darken while flat floors stay clean. Uses AO strength and quality; needs Ambient occlusion on."),
                "AO riêng của Graphics Plus thay cho của game: đo bằng mét và theo hình dạng bề mặt, nên góc và mặt đất dưới đầu bếp và chảo tối đi còn sàn phẳng vẫn sạch. Dùng Độ đậm và Chất lượng AO; cần bật Che khuất môi trường.");
            AoIntensity = Add(config, Lang.Key("Lighting", "Ánh sáng"), "AOIntensity", 1.25f, new AcceptableValueRange<float>(0f, 3f), order--,
                Lang.En("AO strength"), "Độ đậm AO",
                Lang.En("How dark ambient occlusion gets."),
                "AO tối đến mức nào.");
            AoSamples = Add(config, Lang.Key("Lighting", "Ánh sáng"), "AOQuality", AoQuality.Medium, null, order--,
                Lang.En("AO quality"), "Chất lượng AO",
                Lang.En("More samples: smoother ambient occlusion, more work for the graphics card."),
                "Nhiều mẫu hơn: AO mịn hơn, card đồ họa làm việc nhiều hơn.");
            AoRadius = Add(config, Lang.Key("Lighting", "Ánh sáng"), "AORadius", 0.35f, new AcceptableValueRange<float>(0.1f, 1f), order--,
                Lang.En("AO spread"), "Độ lan AO",
                Lang.En("The game's AO measures this on screen, not in metres. Lower spreads the shading wider and darker, but below about 0.25 it turns grainy; higher keeps it tight to corners."),
                "AO của game đo giá trị này trên màn hình, không phải bằng mét. Thấp hơn thì bóng lan rộng và đậm hơn, nhưng dưới khoảng 0,25 sẽ bị lấm tấm; cao hơn thì bóng chỉ sát các góc.");

            PixelLights = Add(config, Lang.Key("Lighting", "Ánh sáng"), "PixelLights", 8, new AcceptableValueRange<int>(0, 16), order--,
                Lang.En("Per-pixel lights"), "Số đèn từng điểm ảnh",
                Lang.En("How many lights can light each object properly (the rest are approximated). 0 = the game's Quality setting."),
                "Bao nhiêu đèn được chiếu sáng đầy đủ lên mỗi vật (số còn lại được tính gần đúng). 0 = theo cài đặt Chất lượng của game.");
            LiveLamps = Add(config, Lang.Key("Lighting", "Ánh sáng"), "LiveLamps", true, null, order--,
                Lang.En("Live lamps"), "Đèn sống động",
                Lang.En("The level's lamps and spotlights are baked into its textures, so they don't light anything that moves. With this on they also light chefs, customers, held food, pans and plates as they pass under them."),
                "Đèn và đèn chiếu của màn chơi được nướng sẵn vào kết cấu, nên không chiếu sáng thứ gì di chuyển. Bật lên thì chúng cũng chiếu sáng đầu bếp, khách, thức ăn đang cầm, chảo và đĩa khi đi qua.");
            RichMaterials = Add(config, Lang.Key("Lighting", "Ánh sáng"), "RichMaterials", true, null, order--,
                Lang.En("Rich materials"), "Chất liệu phong phú",
                Lang.En("Chefs, customers, food, pans and plates get glossy highlights from the sun, fires and lamps, reflections of the kitchen on smooth and metal surfaces, and a soft rim of light. Drawn on top of the game's own materials, so colours and highlights stay the game's."),
                "Đầu bếp, khách, thức ăn, chảo và đĩa có điểm sáng bóng từ mặt trời, lửa và đèn, phản chiếu nhà bếp trên bề mặt nhẵn và kim loại, và một viền sáng mềm. Vẽ chồng lên chất liệu của game, nên màu sắc và hiệu ứng làm nổi vẫn như game.");
            FloorReflections = Add(config, Lang.Key("Lighting", "Ánh sáng"), "FloorReflections", 0.35f, new AcceptableValueRange<float>(0f, 1f), order--,
                Lang.En("Floor reflections"), "Phản chiếu trên sàn",
                Lang.En("The kitchen floor reflects chefs, counters and pans, like a polished floor. 0 = off."),
                "Sàn bếp phản chiếu đầu bếp, quầy và chảo như sàn được đánh bóng. 0 = tắt.");
            LightShafts = Add(config, Lang.Key("Lighting", "Ánh sáng"), "LightShafts", 0.5f, new AcceptableValueRange<float>(0f, 2f), order--,
                Lang.En("Light shafts"), "Tia sáng",
                Lang.En("Sunlight in the air: beams through gaps in walls and trees, and shadows with depth. Only in kitchens with a sun. 0 = off."),
                "Ánh nắng trong không khí: tia sáng xuyên qua khe tường và cây, và bóng đổ có chiều sâu. Chỉ ở những bếp có mặt trời. 0 = tắt.");

            Miniature = Add(config, Lang.Key("Cinematic", "Điện ảnh"), "Miniature", MiniatureMode.Light, null, order--,
                Lang.En("Miniature (depth of field)"), "Mô hình thu nhỏ (độ sâu trường ảnh)",
                Lang.En("Films the kitchen like a model on a table through a long lens: the kitchen stays sharp, what is in front of it and behind it goes soft. Light keeps more of the surroundings readable; Strong is the full miniature look."),
                "Quay nhà bếp như một mô hình đặt trên bàn qua ống kính tele: nhà bếp vẫn nét, phần phía trước và phía sau mờ đi. Nhẹ giữ cảnh xung quanh dễ nhìn hơn; Mạnh là hiệu ứng mô hình đầy đủ.");
            FilmLook = Add(config, Lang.Key("Cinematic", "Điện ảnh"), "FilmLook", true, null, order--,
                Lang.En("Film look"), "Màu phim",
                Lang.En("Renders the kitchen in high dynamic range and develops it like film (ACES): bright flames, lamps and sunlight keep their colour instead of turning flat white, and colours roll off softly. For a glow around bright things, turn on Bloom."),
                "Dựng nhà bếp ở dải tương phản động cao và xử lý màu như phim (ACES): lửa, đèn và nắng giữ được màu thay vì trắng bệt, màu chuyển mềm mại. Muốn có ánh sáng tỏa quanh vật sáng, hãy bật Bloom.");
            KitchenLights = Add(config, Lang.Key("Cinematic", "Điện ảnh"), "KitchenLights", true, null, order--,
                Lang.En("Kitchen lights"), "Ánh sáng bếp",
                Lang.En("Fire pits and barbecues glow, hobs, ovens and fryers light up while they cook, and anything on fire lights the kitchen around it, flickering, and casts shadows when shadows are on."),
                "Bếp lửa trại và lò nướng tỏa sáng, bếp, lò và nồi chiên sáng lên khi đang nấu, và thứ gì bốc cháy cũng chiếu sáng nhà bếp xung quanh, lập lòe, và đổ bóng khi bóng đổ đang bật.");
            KitchenLightStrength = Add(config, Lang.Key("Cinematic", "Điện ảnh"), "KitchenLightStrength", 1f, new AcceptableValueRange<float>(0.25f, 2f), order--,
                Lang.En("Kitchen light strength"), "Độ sáng ánh sáng bếp",
                Lang.En("How bright the kitchen lights are. 1 = as designed."),
                "Ánh sáng bếp sáng đến mức nào. 1 = mặc định.");
            HeatHaze = Add(config, Lang.Key("Cinematic", "Điện ảnh"), "HeatHaze", true, null, order--,
                Lang.En("Heat haze"), "Hơi nóng",
                Lang.En("Hot air shimmers above fires, fire pits and anything cooking."),
                "Không khí nóng lung linh phía trên lửa, bếp lửa trại và những gì đang nấu.");
            Outlines = Add(config, Lang.Key("Cinematic", "Điện ảnh"), "Outlines", OutlineMode.Off, null, order--,
                Lang.En("Ink outlines"), "Viền mực",
                Lang.En("Draws cartoon ink lines around chefs, counters and everything in the kitchen, like a comic. Thin or Bold lines; off by default since it changes the game's art style."),
                "Vẽ đường viền mực kiểu hoạt hình quanh đầu bếp, quầy và mọi thứ trong bếp, như truyện tranh. Viền Mảnh hoặc Đậm; mặc định tắt vì nó đổi phong cách hình ảnh của game.");

            Brightness = Add(config, Lang.Key("Effects", "Hiệu ứng"), "Brightness", 0f, new AcceptableValueRange<float>(-1f, 1f), order--,
                Lang.En("Brightness"), "Độ sáng",
                Lang.En("Exposure in stops. 0 = the game's own brightness."),
                "Độ phơi sáng, tính theo stop. 0 = độ sáng gốc của game.");
            Contrast = Add(config, Lang.Key("Effects", "Hiệu ứng"), "Contrast", 1f, new AcceptableValueRange<float>(0.5f, 1.5f), order--,
                Lang.En("Contrast"), "Độ tương phản",
                Lang.En("1 = the game's own contrast."),
                "1 = độ tương phản gốc của game.");
            Saturation = Add(config, Lang.Key("Effects", "Hiệu ứng"), "Saturation", 1f, new AcceptableValueRange<float>(0f, 2f), order--,
                Lang.En("Saturation"), "Độ bão hòa màu",
                Lang.En("Colour strength. 1 = the game's own colours."),
                "Độ đậm của màu. 1 = màu gốc của game.");
            Bloom = Add(config, Lang.Key("Effects", "Hiệu ứng"), "Bloom", false, null, order--,
                Lang.En("Bloom"), "Hào quang (Bloom)",
                Lang.En("A soft glow around bright things: fire, lamps, white plates. A matter of taste: the game's colours are already bright, so a little goes a long way."),
                "Ánh sáng tỏa mềm quanh vật sáng: lửa, đèn, đĩa trắng. Tùy sở thích: màu của game vốn đã sáng nên chỉ cần một chút.");
            BloomIntensity = Add(config, Lang.Key("Effects", "Hiệu ứng"), "BloomIntensity", 0.3f, new AcceptableValueRange<float>(0f, 3f), order--,
                Lang.En("Bloom strength"), "Độ mạnh Bloom",
                Lang.En("How strong the glow is."),
                "Ánh sáng tỏa mạnh đến đâu.");
            BloomThreshold = Add(config, Lang.Key("Effects", "Hiệu ứng"), "BloomThreshold", 0.95f, new AcceptableValueRange<float>(0f, 2f), order--,
                Lang.En("Bloom threshold"), "Ngưỡng Bloom",
                Lang.En("How bright something must be to glow. Lower: more things glow."),
                "Vật phải sáng đến mức nào mới tỏa sáng. Thấp hơn: nhiều thứ tỏa sáng hơn.");
            Vignette = Add(config, Lang.Key("Effects", "Hiệu ứng"), "Vignette", true, null, order--,
                Lang.En("Vignette"), "Tối viền (Vignette)",
                Lang.En("Keeps the game's darkened screen corners. Off: the whole picture is evenly lit."),
                "Giữ bốn góc màn hình tối như game làm. Tắt: cả khung hình sáng đều.");

            Rename();
        }

        /// <summary>MOD Settings lists sections by this, highest first (without it, alphabetically by
        /// their English names): the switch and preset, then what the preset sets (image, textures,
        /// lighting), then the looks laid over it (cinematic, then colour and glow). The rows of
        /// each section follow the order they are bound in, which the Advanced Graphics screen
        /// (MenuChoice.All) follows too.</summary>
        private static int SectionOrder(string section)
        {
            int at = Array.IndexOf(Sections, section);
            return at < 0 ? 0 : (Sections.Length - at) * 10;
        }

        private static readonly string[] Sections = { "General", "Image", "Textures", "Lighting", "Cinematic", "Effects" };

        private static ConfigEntry<T> Add<T>(ConfigFile config, string section, string key, T value,
            AcceptableValueBase range, int order, string nameEn, string nameVi, string descEn, string descVi)
        {
            var names = new ConfigurationManagerAttributes { Order = order, CategoryOrder = SectionOrder(section) };
            if (typeof(T).IsEnum) names.ObjToStr = EnumLabel;
            // The bound description is written once; TiengViet relabels it live (its mods.tsv), and
            // the names and descriptions MOD Settings shows follow Rename.
            ConfigEntry<T> entry = config.Bind(section, key, value, new ConfigDescription(Lang.T(descEn, descVi), range, names));
            Rows.Add(new Row
            {
                Entry = entry, Names = names,
                NameEn = nameEn, NameVi = nameVi,
                DescEn = descEn, DescVi = descVi,
            });
            return entry;
        }

        /// <summary>Puts the names and descriptions in the language in use; true when they changed.
        /// MOD Settings reads them each time it builds its list.</summary>
        internal static bool Rename()
        {
            string language = Lang.Code;
            if (language == namedIn) return false;
            namedIn = language;
            foreach (Row row in Rows)
            {
                row.Names.DispName = Lang.T(row.NameEn, row.NameVi);
                row.Names.Description = Description(row);
            }
            return true;
        }

        internal static string Name(Row row) { return row.Names.DispName ?? row.Entry.Definition.Key; }

        /// <summary>A setting's description in the language in use.</summary>
        internal static string Description(Row row) { return Lang.T(row.DescEn, row.DescVi); }

        /// <summary>An enum value in words, in the language in use.</summary>
        internal static string EnumLabel(object value)
        {
            if (value == null) return "";
            switch (value.ToString())
            {
                case "Game": return Lang.T("Game", "Theo game");
                case "Off": return Lang.T("Off", "Tắt");
                case "Fxaa": return "FXAA";
                case "Msaa2x": return "MSAA 2x";
                case "Msaa4x": return "MSAA 4x";
                case "Msaa8x": return "MSAA 8x";
                case "Taa": return "TAA";
                case "Hard": return Lang.T("Hard", "Cứng");
                case "Soft": return Lang.T("Soft", "Mềm");
                case "Light": return Lang.T("Light", "Nhẹ");
                case "Thin": return Lang.T("Thin", "Mảnh");
                case "Bold": return Lang.T("Bold", "Đậm");
                case "Strong": return Lang.T("Strong", "Mạnh");
                case "Low": return Lang.T("Low", "Thấp");
                case "Medium": return Lang.T("Medium", "Vừa");
                case "High": return Lang.T("High", "Cao");
                case "VeryHigh": return Lang.T("Very high", "Rất cao");
                case "Ultra": return Lang.T("Ultra", "Siêu cao");
                case "One": return "1";
                case "Two": return "2";
                case "Four": return "4";
                case "X2": return "2x";
                case "X4": return "4x";
                case "X8": return "8x";
                case "X16": return "16x";
                case "FollowGame": return Lang.T("Game's Quality", "Theo Chất lượng của game");
                case "Highest": return Lang.T("Highest", "Cao nhất");
                case "Custom": return Lang.T("Custom", "Tùy chỉnh");
                default: return value.ToString();
            }
        }
    }
}
