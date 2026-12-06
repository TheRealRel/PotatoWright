// PotatoWright - generic building pieces for Valheim: wooden mannequins (Ask and Embla) in every pose and emote, and
// hanging ropes and chains (swags) between any two points.
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;

namespace PotatoWright
{
    // Every piece here needs to be on the server and every player: no process filter, so dedicated servers load it and
    // know the pieces (a server deletes pieces it doesn't know).
    [BepInPlugin(Id, "PotatoWright", Version)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "potato.wright", Version = "1.2.0";

        // Test builds log what they do (Debug); releases don't.
        internal const bool TestBuild = true;

        internal const string Tag = "[PotatoWright]";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            SwagPieces.Longest = Config.Bind("1 - Ropes and chains", "Ropes and chains: longest", false, new BepInEx.Configuration.ConfigDescription(
                "Ropes and chains reach up to 64 m instead of 48 m. 64 m is the longest that still shows for every player at either end, whatever their simulation distance (the game only creates a rope while the area of its first end is loaded around the player).",
                null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
            Waystones.Bind(Config);
            Assets.Dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Info.Location), "assets");
            AddTranslations();
            PrefabManager.OnVanillaPrefabsAvailable += AddPieces;
            new Harmony(Id).PatchAll(Assembly.GetExecutingAssembly());
        }

        private void Update()
        {
            WayWindow.Tick();
        }

        internal static void Debug(string message)
        {
            if (TestBuild)
            {
                Log.LogInfo(message);
            }
        }

        private static void AddPieces()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= AddPieces;
            try
            {
                MannequinPieces.Create();
            }
            catch (System.Exception e)
            {
                Log.LogError("Mannequins not added: " + e);
            }
            try
            {
                SwagPieces.Create();
            }
            catch (System.Exception e)
            {
                Log.LogError("Ropes and chains not added: " + e);
            }
            try
            {
                ScaffoldPiece.Create();
            }
            catch (System.Exception e)
            {
                Log.LogError("Scaffold not added: " + e);
            }
            try
            {
                HangPieces.Create();
            }
            catch (System.Exception e)
            {
                Log.LogError("Hangings not added: " + e);
            }
            try
            {
                PortcullisPiece.Create();
            }
            catch (System.Exception e)
            {
                Log.LogError("Portcullis not added: " + e);
            }
            try
            {
                Waystones.Create();
            }
            catch (System.Exception e)
            {
                Log.LogError("Stones not added: " + e);
            }
        }

        private static void AddTranslations()
        {
            LocalizationManager.Instance.GetLocalization().AddTranslation("English", new Dictionary<string, string>
            {
                { "potatowright_mannequin_male", "Ask" },
                { "potatowright_mannequin_female", "Embla" },
                { "potatowright_emote", "emote" },
                { "potatowright_mannequin_description", "A wooden mannequin to dress in armor and weapons. Its color, and whether it stands on its wooden base, are set in the panel beside this menu; place it on a mannequin to recolor that one." },
                { "potatowright_mannequin_color", "Mannequin color" },
                { "potatowright_hue", "Hue" },
                { "potatowright_saturation", "Saturation" },
                { "potatowright_brightness", "Brightness" },
                { "potatowright_natural_wood", "Natural wood" },
                { "potatowright_recolor", "Recolor" },
                { "potatowright_base", "Base" },
                { "potatowright_base_on", "On" },
                { "potatowright_base_off", "Off" },
                { "potatowright_menu_mannequins", "Mannequins" },
                { "potatowright_menu_ask_poses", "Ask: Poses" },
                { "potatowright_menu_ask_emotes", "Ask: Emotes" },
                { "potatowright_menu_embla_poses", "Embla: Poses" },
                { "potatowright_menu_embla_emotes", "Embla: Emotes" },
                { "piece_potatowright_swag_rope", "Rope" },
                { "piece_potatowright_swag_iron", "Iron chain" },
                { "piece_potatowright_swag_bronze", "Bronze chain" },
                { "piece_potatowright_swag_blackmetal", "Black metal chain" },
                { "piece_potatowright_swag_description", "Hangs between two points. Click the first end, roll the mouse wheel to set the sag, then click the second end (up to 48 m, or 64 m when the server allows it). It falls if either end loses what it hangs from." },
                { "potatowright_swag_first", "First end set. Wheel: sag. Click the second end." },
                { "potatowright_swag_cancel", "First end dropped" },
                { "potatowright_swag_toolong", "Too long: up to" },
                { "potatowright_swag_tooshort", "Too short" },
                { "potatowright_swag_sag", "Sag" },
                { "piece_potatowright_scaffold", "Scaffold" },
                { "piece_potatowright_scaffold_description", "A wooden frame to build from: a ladder on one side, a plank deck on the other. Frames stack and step up as stairs, line up at their corners and open into each other where they meet; the top one has a guard rail, and every third step up a stair stands on long legs. A frame falls when what it stands on is removed and nothing else holds it." },
                { "piece_potatowright_hang_lantern", "Hanging lantern: Dvergr" },
                { "piece_potatowright_hang_lantern_description", "Aim at a rope or chain and click: it hangs there and lights up like the game's lanterns. It falls when its rope or chain goes." },
                { "piece_potatowright_hang_lantern_hooded", "Hanging lantern: hooded" },
                { "piece_potatowright_hang_lantern_hooded_description", "A hooded lantern that throws its beam out and down. Aim at a rope or chain, turn it with the mouse wheel and click. It falls when its rope or chain goes." },
                { "piece_potatowright_hang_lantern_deepnorth", "Hanging lantern: Deep North" },
                { "piece_potatowright_hang_lantern_deepnorth_description", "The Deep North's iron lamp. Aim at a rope or chain and click. It falls when its rope or chain goes." },
                { "piece_potatowright_hang_brazier", "Hanging brazier" },
                { "piece_potatowright_hang_brazier_description", "The game's hanging brazier, hung from a rope or chain by the top of its chains: aim at it and click. Burns coal and warms like the game's. It falls when its rope or chain goes." },
                { "piece_potatowright_hang_herbs", "Drying herbs" },
                { "piece_potatowright_hang_herbs_description", "Thistles and dandelions hung heads down. Aim at a rope or chain and click: they hang there. They fall when their rope or chain goes." },
                { "piece_potatowright_bunting", "Pennant bunting" },
                { "piece_potatowright_bunting_description", "Flags along a whole rope or chain: aim at it and click. Mouse wheel: many colours, banner cloth or one colour, with or without runes. It falls when its rope or chain goes." },
                { "potatowright_hang_aim", "Aim at a rope or chain" },
                { "piece_potatowright_bridge", "Gjallarbrú (rope bridge)" },
                { "piece_potatowright_bridge_description", "A plank bridge on hand ropes between two points. Click the first end, roll the mouse wheel to set the sag, then click the second end (up to 32 m). It falls if either end loses what it rests on." },
                { "piece_potatowright_valgrind", "Valgrind (portcullis)" },
                { "piece_potatowright_valgrind_description", "A 2 m section of oak and iron portcullis. Snap sections side by side between two Valgrind pillars for any width, under Valgrind lintels. E (here or on a pillar's lever) raises the whole row into the lintel, or drops it." },
                { "piece_potatowright_valgrind_pillar", "Valgrind pillar" },
                { "piece_potatowright_valgrind_pillar_description", "A stone pillar with a lever in its slit. Put one on each side of a row of Valgrind portcullis sections; its lever works the row beside it." },
                { "piece_potatowright_valgrind_span", "Valgrind lintel" },
                { "piece_potatowright_valgrind_span_description", "One stone lintel from pillar to pillar, any length up to 12 m. Click the top of one Valgrind pillar, then the top of the other: the raised portcullis hides inside." },
                { "potatowright_span_first", "First end set. Click the top of the other pillar." },
                { "piece_potatowright_valgrind_lintel", "Valgrind lintel section (old)" },
                { "piece_potatowright_valgrind_lintel_description", "A 1 m stone section, as wide as a pillar. Snap one on each pillar and a row between them over the gate; the raised portcullis hides inside." },
                { "potatowright_valgrind_raise", "Raise" },
                { "potatowright_valgrind_lower", "Lower" },
                { "potatowright_valgrind_nogate", "No portcullis next to this pillar" },
                { "piece_potatowright_bifrost", "Bifröst Stone" },
                { "piece_potatowright_bifrost_description", "The hub of a stone network. Every Bautasteinn within reach joins it. E: the network list; pick a stone to go there." },
                { "piece_potatowright_bauta", "Bautasteinn" },
                { "piece_potatowright_bauta_description", "A standing stone that joins the nearest Bifröst Stone. E: go to the Bifröst Stone. Hold E: the network list." },
                { "potatowright_way_tohub", "Go to the Bifröst Stone" },
                { "potatowright_way_list", "Stone network" },
                { "potatowright_way_hold", "Hold" },
                { "potatowright_way_name", "Name this stone" },
                { "potatowright_way_title", "Stone network" },
                { "potatowright_way_here", "(you are here)" },
                { "potatowright_way_more", "more stones not shown" },
                { "potatowright_way_nohub", "No Bifröst Stone within reach" },
                { "potatowright_way_attached", "Can't travel while seated or holding on" },
            });
            LocalizationManager.Instance.GetLocalization().AddTranslation("English", HangPieces.LookTranslations());
        }
    }
}
