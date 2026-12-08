// The stone network (PotatoWright 1.2.0, the user's ask 2026-12-03: "Place one hub and you can connect a number of smaller
// stones around the base ... press e and it snaps you to the hub, hold e and it brings up the network (removing the need
// for multiple portals)").
// - Bifröst Stone (PotatoWright_BifrostStone): the hub. Bautasteinn (PotatoWright_Bautasteinn): the small stones, named
//   after the standing stones raised beside roads (Hávamál 72).
// - A Bautasteinn belongs to the nearest Bifröst Stone within the reach (server setting "2 - Stones", default 200 m).
//   Nothing is stored about the link: the server works out the network from the stones' positions every time it is
//   asked, so a stone placed, moved or removed is right at once, and every stone of the network is found even when the
//   asking player has only the area around them loaded (the server holds every object of the world).
// - Tap E on a Bautasteinn: snap to its hub. Hold E (0.4 s) on either stone, or tap E on the hub: the network list; pick a
//   stone to go there. Shift + E: name the stone (like a portal's tag; ward rules apply).
// - Going: the game's portal rules (no portals world modifier; boss rule), except that ore, metal and other items
//   portals refuse may go by default (server setting "Stones: carry anything", the user 2026-12-04). Inside the loaded
//   area it is an instant snap with a small rainbow portal effect at both ends; further out it is the game's teleport.
// Saved in worlds: never rename the prefabs or the ZDO key.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace PotatoWright
{
    internal static class Waystones
    {
        internal const string HubName = "PotatoWright_BifrostStone", StoneName = "PotatoWright_Bautasteinn";
        internal static readonly int HubHash = HubName.GetStableHashCode(), StoneHash = StoneName.GetStableHashCode();
        internal static readonly int NameKey = "PotatoWright_wayName".GetStableHashCode();
        internal const float HoldTime = 0.4f;
        private const string AskRpc = "PotatoWright_WayAsk", ListRpc = "PotatoWright_WayList";

        internal static ConfigEntry<float> Reach;
        internal static ConfigEntry<bool> CarryAll;

        // The models' sizes (metres, height): the hub is a tall standing stone, the Bautasteinn chest high.
        internal const float HubHeight = 2.6f, StoneHeight = 1.3f;

        internal static void Bind(ConfigFile config)
        {
            Reach = config.Bind("2 - Stones", "Stones: reach", 200f, new ConfigDescription(
                "How far (metres) a Bautasteinn may stand from its Bifröst Stone. Each Bautasteinn joins the nearest Bifröst Stone within this reach.",
                new AcceptableValueRange<float>(20f, 500f), new ConfigurationManagerAttributes { IsAdminOnly = true }));
            CarryAll = config.Bind("2 - Stones", "Stones: carry anything", true, new ConfigDescription(
                "Players may travel by the stones carrying ore and other items that portals refuse.",
                null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
        }

        internal static void Create()
        {
            Make(HubName, "$piece_potatowright_bifrost", "$piece_potatowright_bifrost_description", true,
                new[] { new RequirementConfig("Stone", 20, 0, true), new RequirementConfig("GreydwarfEye", 10, 0, true), new RequirementConfig("SurtlingCore", 2, 0, true) });
            Make(StoneName, "$piece_potatowright_bauta", "$piece_potatowright_bauta_description", false,
                new[] { new RequirementConfig("Stone", 8, 0, true), new RequirementConfig("GreydwarfEye", 2, 0, true) });
        }

        private static void Make(string name, string title, string description, bool hub, RequirementConfig[] cost)
        {
            CustomPiece custom = new CustomPiece(name, "stone_pillar", new PieceConfig
            {
                Name = title,
                Description = description,
                PieceTable = "Hammer",
                Category = "Misc",
                CraftingStation = "piece_workbench",
                Requirements = cost,
            });
            GameObject prefab = custom.PiecePrefab;
            if (!prefab)
            {
                Debug.LogWarning(Plugin.Tag + " stone_pillar not found; no " + name + ".");
                return;
            }
            string model = hub ? "bifrost" : "bautasteinn";
            float height = hub ? HubHeight : StoneHeight;
            Mesh mesh = Assets.LoadMesh(model);
            PieceLook look = mesh ? new PieceLook(model, 1f, 0f, "ironchest", null, 0f) : null;
            if (mesh && look != null)
            {
                // The pillar's own parts go: its pieces, snap points and colliders; the stone's model and one collider
                // in their place. Its WearNTear (stone, its place and break effects) stays, pointed at the new model.
                foreach (Transform child in prefab.transform.Cast<Transform>().ToList())
                {
                    Object.DestroyImmediate(child.gameObject);
                }
                foreach (Collider c in prefab.GetComponents<Collider>())
                {
                    Object.DestroyImmediate(c);
                }
                float scale = height / Mathf.Max(0.01f, mesh.bounds.size.y);
                GameObject body = new GameObject("New");
                body.layer = prefab.layer;
                body.transform.SetParent(prefab.transform, false);
                GameObject shape = new GameObject("model");
                shape.layer = prefab.layer;
                shape.transform.SetParent(body.transform, false);
                shape.transform.localScale = Vector3.one * scale;
                shape.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer r = shape.AddComponent<MeshRenderer>();
                r.sharedMaterial = look.Material;
                MeshCollider col = shape.AddComponent<MeshCollider>();
                col.sharedMesh = mesh;
                col.convex = true;
                WearNTear wear = prefab.GetComponent<WearNTear>();
                if (wear)
                {
                    wear.m_new = body;
                    wear.m_worn = body;
                    wear.m_broken = body;
                    wear.m_wet = null;
                    wear.m_fragmentRoots = null;
                    // Centre of mass in the middle of the stone, not at its foot: from the foot the game found no support
                    // under it on a stone floor and broke it as soon as it was placed (the user's recording, 2026-12-03).
                    wear.m_comOffset = new Vector3(0f, height / 2f, 0f);
                    // Iron rules for support, so it stands on any floor. Stone needs 100 support and a wood floor gives at
                    // most 100, so on wood the game broke it (the user, 2026-12-08: "It breaks on wood", on Prime).
                    wear.m_materialType = WearNTear.MaterialType.Iron;
                }
            }
            else
            {
                Debug.LogWarning(Plugin.Tag + " The " + model + " model is missing; " + name + " keeps the stone pillar's look.");
            }
            Piece piece = prefab.GetComponent<Piece>();
            if (piece)
            {
                piece.m_comfort = 0;
                piece.m_groundOnly = false;
            }
            prefab.AddComponent<Waystone>().Hub = hub;
            prefab.AddComponent<ShipSteady>();
            // The carving glows (the user, 2026-12-04: "Can both stones have glow? The small one in the swirl and the
            // large one in the knot work"): see StoneGlow.
            if (mesh) prefab.AddComponent<StoneGlow>().Kind = model;
            // Build menu icon drawn from the stone's own model, carved face toward the viewer.
            if (mesh && piece)
            {
                Sprite icon = PieceIcons.FromRenderers(name, prefab, Quaternion.Euler(8f, 20f, 0f));
                if (icon) piece.m_icon = icon;
                Plugin.Debug("Stones: icon for " + name + " " + (bool)icon);
            }
            PieceManager.Instance.AddPiece(custom);
        }

        // ---- Server: the network around a point ----

        internal struct Entry
        {
            internal bool Hub;
            internal Vector3 Position;
            internal Quaternion Rotation;
            internal string Name;
        }

        internal static void RegisterRpcs()
        {
            if (ZRoutedRpc.instance == null)
            {
                return;
            }
            ZRoutedRpc.instance.Register<Vector3, int>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<ZPackage>(ListRpc, RPC_List);
        }

        // On the server: from a stone at "at", the network's hub and stones; sent back to the one who asked. "what" is
        // passed back unchanged (0 go to the hub, 1 open the list).
        private static void RPC_Ask(long sender, Vector3 at, int what)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return;
            }
            ZPackage reply = new ZPackage();
            reply.Write(what);
            reply.Write(at);
            List<Entry> network = Network(at);
            reply.Write(network.Count);
            foreach (Entry e in network)
            {
                reply.Write(e.Hub);
                reply.Write(e.Position);
                reply.Write(e.Rotation);
                reply.Write(e.Name ?? "");
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, ListRpc, reply);
        }

        // The hub nearest "at" within the reach, then every Bautasteinn whose nearest hub (within the reach) is that one.
        // An empty list: no hub in reach. The hub is always first.
        internal static List<Entry> Network(Vector3 at)
        {
            float reach = Reach.Value;
            List<ZDO> near = Find(at, reach * 3f);
            List<ZDO> hubs = new List<ZDO>();
            List<ZDO> stones = new List<ZDO>();
            foreach (ZDO z in near)
            {
                int prefab = z.GetPrefab();
                if (prefab == HubHash) hubs.Add(z);
                else if (prefab == StoneHash) stones.Add(z);
            }
            List<Entry> result = new List<Entry>();
            ZDO hub = Nearest(hubs, at, reach);
            if (hub == null)
            {
                return result;
            }
            result.Add(ToEntry(hub, true));
            List<Entry> members = new List<Entry>();
            foreach (ZDO s in stones)
            {
                if (Nearest(hubs, s.GetPosition(), reach) == hub)
                {
                    members.Add(ToEntry(s, false));
                }
            }
            members.Sort((a, b) => Vector3.Distance(a.Position, hub.GetPosition()).CompareTo(Vector3.Distance(b.Position, hub.GetPosition())));
            result.AddRange(members);
            return result;
        }

        private static Entry ToEntry(ZDO z, bool hub)
        {
            return new Entry { Hub = hub, Position = z.GetPosition(), Rotation = z.GetRotation(), Name = Clean(z.GetString(NameKey, "")) };
        }

        private static ZDO Nearest(List<ZDO> list, Vector3 at, float reach)
        {
            ZDO best = null;
            float bestDistance = reach;
            foreach (ZDO z in list)
            {
                float d = Vector3.Distance(z.GetPosition(), at);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = z;
                }
            }
            return best;
        }

        // Every object the server holds in the zones within "radius" of "at" (zones are 64 m).
        private static List<ZDO> Find(Vector3 at, float radius)
        {
            List<ZDO> list = new List<ZDO>();
            HashSet<ZoneSystem.SectorIndex> visited = new HashSet<ZoneSystem.SectorIndex>();
            Vector2s centre = ZoneSystem.GetZone(at);
            int zones = Mathf.CeilToInt(radius / 64f);
            for (int x = -zones; x <= zones; x++)
            {
                for (int y = -zones; y <= zones; y++)
                {
                    ZDOMan.instance.FindObjects(new Vector2s((short)(centre.x + x), (short)(centre.y + y)), list, visited);
                }
            }
            return list;
        }

        internal static string Clean(string text)
        {
            return string.IsNullOrEmpty(text) ? "" : text.Replace("<", "").Replace(">", "").Trim();
        }

        // ---- Client: the answer ----

        private static Vector3 s_askedAt;

        internal static void Ask(Vector3 at, int what)
        {
            if (ZRoutedRpc.instance == null)
            {
                return;
            }
            s_askedAt = at;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), AskRpc, at, what);
        }

        private static void RPC_List(long sender, ZPackage pkg)
        {
            Player player = Player.m_localPlayer;
            if (player == null)
            {
                return;
            }
            int what = pkg.ReadInt();
            Vector3 at = pkg.ReadVector3();
            int count = pkg.ReadInt();
            List<Entry> network = new List<Entry>(count);
            for (int i = 0; i < count; i++)
            {
                network.Add(new Entry { Hub = pkg.ReadBool(), Position = pkg.ReadVector3(), Rotation = pkg.ReadQuaternion(), Name = Clean(pkg.ReadString()) });
            }
            Plugin.Debug("Stones: answer " + what + " from " + at + ", " + count + " in the network.");
            if (Vector3.Distance(at, s_askedAt) > 0.5f)
            {
                return;
            }
            if (network.Count == 0)
            {
                player.Message(MessageHud.MessageType.Center, "$potatowright_way_nohub");
                return;
            }
            if (what == 0)
            {
                Travel.Go(player, network[0]);
            }
            else
            {
                WayWindow.Open(network, at);
            }
        }

        // The name shown for a stone: its own, else the hub's "Bifröst" or the stone's direction and distance from the hub.
        internal static string DisplayName(Entry e, Entry hub)
        {
            if (!string.IsNullOrEmpty(e.Name))
            {
                return e.Name;
            }
            if (e.Hub)
            {
                return Localization.instance.Localize("$piece_potatowright_bifrost");
            }
            Vector3 d = e.Position - hub.Position;
            d.y = 0f;
            string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            float angle = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            int i = Mathf.RoundToInt(((angle + 360f) % 360f) / 45f) % 8;
            return Localization.instance.Localize("$piece_potatowright_bauta") + " " + dirs[i] + " " + Mathf.RoundToInt(d.magnitude).ToString(CultureInfo.InvariantCulture) + " m";
        }
    }

    // On each placed stone: hover text, E (tap and hold), Shift + E to name it.
    public sealed class Waystone : MonoBehaviour, Hoverable, Interactable, TextReceiver
    {
        public bool Hub;

        private ZNetView m_nview;

        private static Waystone s_pressed;
        private static float s_pressTime;
        private static bool s_held;

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            if (m_nview == null || m_nview.GetZDO() == null)
            {
                enabled = false;
                return;
            }
            m_nview.Register<string>("PotatoWright_SetWayName", RPC_SetName);
        }

        public float GetHoverOffset()
        {
            return 0f;
        }

        public string GetHoverName()
        {
            return Hub ? "$piece_potatowright_bifrost" : "$piece_potatowright_bauta";
        }

        public string GetHoverText()
        {
            string name = GetText();
            string head = Localization.instance.Localize(GetHoverName()) + (string.IsNullOrEmpty(name) ? "" : " \"" + name + "\"");
            string keys = Hub
                ? "[<color=yellow><b>$KEY_Use</b></color>] $potatowright_way_list"
                : "[<color=yellow><b>$KEY_Use</b></color>] $potatowright_way_tohub\n[$potatowright_way_hold <color=yellow><b>$KEY_Use</b></color>] $potatowright_way_list";
            keys += "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] $potatowright_way_name";
            return head + "\n" + Localization.instance.Localize(keys);
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !(user is Player player) || player != Player.m_localPlayer)
            {
                return false;
            }
            if (alt)
            {
                if (!PrivateArea.CheckAccess(transform.position))
                {
                    return true;
                }
                TextInput.instance.RequestText(this, "$potatowright_way_name", 20);
                return true;
            }
            s_pressed = this;
            s_pressTime = Time.time;
            s_held = false;
            return false;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return false;
        }

        // The tap or the hold, decided on the local player's button: released before HoldTime is a tap.
        private void Update()
        {
            if (s_pressed != this)
            {
                return;
            }
            bool down = ZInput.GetButton("Use") || ZInput.GetButton("JoyUse");
            float held = Time.time - s_pressTime;
            if (!s_held && held >= Waystones.HoldTime)
            {
                s_held = true;
                s_pressed = null;
                Waystones.Ask(transform.position, 1);
                return;
            }
            if (!down)
            {
                s_pressed = null;
                Waystones.Ask(transform.position, Hub ? 1 : 0);
            }
        }

        public string GetText()
        {
            return m_nview != null && m_nview.GetZDO() != null ? Waystones.Clean(m_nview.GetZDO().GetString(Waystones.NameKey, "")) : "";
        }

        public void SetText(string text)
        {
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.InvokeRPC("PotatoWright_SetWayName", Waystones.Clean(text));
            }
        }

        private void RPC_SetName(long sender, string text)
        {
            if (m_nview.IsValid() && m_nview.IsOwner())
            {
                m_nview.GetZDO().Set(Waystones.NameKey, Waystones.Clean(text));
            }
        }
    }

    // Going to a stone: the game's portal rules, then an instant snap inside the loaded area or the game's teleport.
    internal static class Travel
    {
        private static float s_last = -10f;

        internal static void Go(Player player, Waystones.Entry target)
        {
            if (Time.time - s_last < 1f || player.IsTeleporting() || player.IsDead() || player.InCutscene())
            {
                return;
            }
            if (player.IsAttached())
            {
                player.Message(MessageHud.MessageType.Center, "$potatowright_way_attached");
                return;
            }
            ZoneSystem zs = ZoneSystem.instance;
            if (zs != null && zs.GetGlobalKey(GlobalKeys.NoPortals))
            {
                player.Message(MessageHud.MessageType.Center, "$msg_blocked");
                return;
            }
            if (zs != null && zs.GetGlobalKey(GlobalKeys.NoBossPortals) && (RandEventSystem.instance.GetBossEvent() != null || (zs.GetGlobalKey(GlobalKeys.activeBosses, out float bosses) && bosses > 0f)))
            {
                player.Message(MessageHud.MessageType.Center, "$msg_blockedbyboss");
                return;
            }
            if (!player.IsTeleportable(Waystones.CarryAll.Value))
            {
                player.Message(MessageHud.MessageType.Center, "$msg_noteleport");
                return;
            }
            s_last = Time.time;
            Vector3 forward = target.Rotation * Vector3.forward;
            if (ZNetScene.instance != null && ZNetScene.instance.IsAreaReady(target.Position) && Vector3.Distance(player.transform.position, target.Position) < 300f)
            {
                Vector3 spot = FreeSpot(target.Position, target.Rotation, out Vector3 look);
                Effect(player.transform.position);
                player.transform.position = spot;
                player.m_body.position = spot;
                player.m_body.linearVelocity = Vector3.zero;
                player.m_maxAirAltitude = spot.y;
                player.SetLookDir(look);
                Effect(spot);
                Plugin.Debug("Stones: snapped to " + spot);
                return;
            }
            player.TeleportTo(target.Position + forward * 1.4f + Vector3.up * 0.5f, target.Rotation, distantTeleport: true);
            Plugin.Debug("Stones: teleport to " + target.Position);
        }

        // A free spot beside the stone for a standing player: in front, then behind, then the sides, on the floor there.
        private static Vector3 FreeSpot(Vector3 stone, Quaternion rotation, out Vector3 look)
        {
            Vector3[] sides = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            int mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
            foreach (Vector3 side in sides)
            {
                Vector3 dir = rotation * side;
                dir.y = 0f;
                dir.Normalize();
                Vector3 top = stone + dir * 1.4f + Vector3.up * 2.2f;
                if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, 4f, mask))
                {
                    continue;
                }
                Vector3 feet = hit.point + Vector3.up * 0.05f;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.6f, 0.35f, mask))
                {
                    continue;
                }
                look = dir;
                return feet;
            }
            Vector3 f = rotation * Vector3.forward;
            f.y = 0f;
            look = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            return stone + look * 1.4f + Vector3.up * 0.5f;
        }

        // The portal flash at both ends of a snap: the game's portal effect at half its size (the user, 2026-12-04:
        // "reduce the size of the portal effect"), with its own particles and nothing added, only their colour changed
        // ("Instead of adding particle affects- just redial the colors"): see RainbowFx.
        internal const float EffectScale = 0.5f;

        private static void Effect(Vector3 at)
        {
            GameObject fx = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("fx_portal_stone_connected") ?? PrefabManager.Instance.GetPrefab("fx_portal_stone_connected") : null;
            if (fx == null) return;
            GameObject go = Object.Instantiate(fx, at, Quaternion.identity);
            go.transform.localScale = Vector3.one * EffectScale;
            foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            foreach (Light light in go.GetComponentsInChildren<Light>(true))
            {
                light.range *= EffectScale;
            }
            go.AddComponent<RainbowFx>();
        }
    }

    // Colours the portal effect as a rainbow ring. Every particle system keeps its own particles, size, fade and timing;
    // only each spark's colour is set, by where it is around the effect's centre, so the hues run round the ring in
    // order (red, orange, yellow, green, blue, violet) and sparks side by side are always near the same colour. The ring
    // turns slowly. The effect's materials are tinted blue, which would swallow the reds and yellows, so their tint
    // becomes a grey of the same strength. Its light drifts through the same colours.
    internal sealed class RainbowFx : MonoBehaviour
    {
        private const float TurnSeconds = 3f, Saturation = 0.75f;
        private ParticleSystem[] m_systems;
        private ParticleSystem.Particle[] m_buffer = new ParticleSystem.Particle[256];
        private Light[] m_lights;
        private float m_start;

        private void Awake()
        {
            m_start = Time.time;
            m_systems = GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem ps in m_systems)
            {
                ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
                if (r == null || r.material == null) continue;
                foreach (string prop in new[] { "_TintColor", "_Color", "_EmissionColor" })
                {
                    if (!r.material.HasProperty(prop)) continue;
                    Color t = r.material.GetColor(prop);
                    float v = Mathf.Max(t.r, Mathf.Max(t.g, t.b));
                    r.material.SetColor(prop, new Color(v, v, v, t.a));
                }
            }
            m_lights = GetComponentsInChildren<Light>(true);
        }

        private void LateUpdate()
        {
            float turn = (Time.time - m_start) / TurnSeconds;
            Vector3 centre = transform.position;
            foreach (ParticleSystem ps in m_systems)
            {
                if (ps == null) continue;
                int n = ps.particleCount;
                if (n == 0) continue;
                if (m_buffer.Length < n) m_buffer = new ParticleSystem.Particle[n];
                n = ps.GetParticles(m_buffer, n);
                bool world = ps.main.simulationSpace == ParticleSystemSimulationSpace.World;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = world ? m_buffer[i].position - centre : ps.transform.TransformPoint(m_buffer[i].position) - centre;
                    float hue = Mathf.Repeat(Mathf.Atan2(p.z, p.x) / (2f * Mathf.PI) + turn, 1f);
                    Color32 was = m_buffer[i].startColor;
                    Color c = Color.HSVToRGB(hue, Saturation, 1f);
                    m_buffer[i].startColor = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), was.a);
                }
                ps.SetParticles(m_buffer, n);
            }
            foreach (Light light in m_lights)
            {
                if (light != null) light.color = Color.HSVToRGB(Mathf.Repeat(turn, 1f), 0.6f, 1f);
            }
        }
    }

    // A stone's glowing carving: the Bautasteinn's spiral channel and the knotwork round the Bifröst Stone's hole. A copy
    // of the stone's model, a hair larger, drawn with the game's additive glow shader (the one its portal sparks use) and
    // a mask painted for the carving (<model>_g.png: black everywhere else, so nothing else changes), plus a small light.
    // Its colour drifts slowly through the rainbow, like the stones' portal effect.
    internal sealed class StoneGlow : MonoBehaviour
    {
        public string Kind;   // public, so Unity copies it from the prefab to each placed stone
        private const float TurnSeconds = 12f, Strength = 1.6f;
        private static readonly Dictionary<string, Material> s_materials = new Dictionary<string, Material>();
        private static Shader s_shader;
        private static bool s_looked;
        private Material m_material;
        private Light m_light;
        private float m_phase;

        private void Start()
        {
            if (GUIManager.IsHeadless() || string.IsNullOrEmpty(Kind)) return;
            Transform model = transform.Find("New/model");
            MeshFilter source = model ? model.GetComponent<MeshFilter>() : null;
            Material shared = Shared(Kind);
            if (source == null || source.sharedMesh == null || shared == null) return;
            GameObject glow = new GameObject("glow");
            glow.layer = model.gameObject.layer;
            glow.transform.SetParent(model, false);
            glow.AddComponent<MeshFilter>().sharedMesh = WhiteCopy(Kind, source.sharedMesh, Lift / Mathf.Max(0.01f, model.lossyScale.y));
            MeshRenderer r = glow.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            m_material = new Material(shared);
            r.sharedMaterial = m_material;
            // The light sits at the carving, in front of the stone (and behind it too for the hub, whose knotwork rings
            // the hole on both faces).
            Bounds b = source.sharedMesh.bounds;
            Vector3 at = Kind == "bifrost" ? new Vector3(0f, 1.383f / 1.9f * b.size.y, 0f) : new Vector3(0f, 1.197f / 1.895f * b.size.y, b.max.z + 0.15f);
            GameObject lamp = new GameObject("glow_light");
            lamp.transform.SetParent(model, false);
            lamp.transform.localPosition = at;
            m_light = lamp.AddComponent<Light>();
            m_light.type = LightType.Point;
            m_light.range = Kind == "bifrost" ? 2.6f : 1.8f;
            m_light.intensity = 0.5f;   // the carving itself carries the glow; the light only spills a little round it
            m_light.shadows = LightShadows.None;
            // Each stone starts at its own place in the rainbow, so a row of stones isn't all one colour.
            m_phase = Mathf.Repeat(transform.position.x * 0.013f + transform.position.z * 0.007f, 1f);
            Apply();
        }

        private void Update()
        {
            if (m_material != null) Apply();
        }

        private void Apply()
        {
            Color c = Color.HSVToRGB(Mathf.Repeat(Time.time / TurnSeconds + m_phase, 1f), 0.55f, 1f);
            if (m_material.HasProperty("_TintColor")) m_material.SetColor("_TintColor", c * (0.5f * Strength));
            if (m_material.HasProperty("_Color")) m_material.SetColor("_Color", c * Strength);
            if (m_light != null) m_light.color = c;
        }

        // The model's mesh with white vertex colours: particle shaders multiply by the vertex colour.
        private static readonly Dictionary<string, Mesh> s_meshes = new Dictionary<string, Mesh>();
        // The glow layer floats this far off the stone (metres). Drawn right on the surface, the stone and the glow took
        // turns being in front from frame to frame and the carving flickered (Amar, test-u: "flickering definitely needs
        // to be reigned in"); a clear gap keeps the glow always in front. It is see-through light, so the gap can't be seen.
        private const float Lift = 0.012f;

        // The model's mesh with white vertex colours (particle shaders multiply by the vertex colour), every point pushed
        // out along the surface. Points at one spot move together (along their averaged normal), so the layer stays whole.
        private static Mesh WhiteCopy(string kind, Mesh source, float lift)
        {
            if (s_meshes.TryGetValue(kind, out Mesh m) && m != null) return m;
            m = Object.Instantiate(source);
            m.name = source.name + "_glow";
            Vector3[] v = m.vertices;
            Vector3[] n = m.normals;
            if (n != null && n.Length == v.Length)
            {
                Dictionary<Vector3, Vector3> sum = new Dictionary<Vector3, Vector3>();
                for (int i = 0; i < v.Length; i++)
                {
                    sum.TryGetValue(v[i], out Vector3 acc);
                    sum[v[i]] = acc + n[i];
                }
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 dir = sum[v[i]];
                    if (dir.sqrMagnitude < 1e-8f) dir = n[i];
                    v[i] += dir.normalized * lift;
                }
                m.vertices = v;
                m.RecalculateBounds();
            }
            Color32[] white = new Color32[m.vertexCount];
            for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
            m.colors32 = white;
            s_meshes[kind] = m;
            return m;
        }

        private static Material Shared(string kind)
        {
            if (s_materials.TryGetValue(kind, out Material m)) return m;
            Shader shader = Additive();
            if (shader == null) return null;
            string path = System.IO.Path.Combine(Assets.Dir, kind + "_g.png");
            if (!System.IO.File.Exists(path))
            {
                Plugin.Log.LogWarning("Missing " + path);
                s_materials[kind] = null;
                return null;
            }
            Texture2D mask = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = kind + "_g", wrapMode = TextureWrapMode.Repeat };
            ImageConversion.LoadImage(mask, System.IO.File.ReadAllBytes(path), true);
            mask.filterMode = FilterMode.Bilinear;
            m = new Material(shader) { name = "potato_" + kind + "_glow" };
            m.mainTexture = mask;
            // The game draws soft particles: an additive surface fades out where it lies close in front of something solid,
            // and the glow sits a hair off the stone, so it faded to nothing (test-t: only the light showed, not the
            // carving). A huge fade factor keeps it at full strength right against the stone.
            if (m.HasProperty("_InvFade")) m.SetFloat("_InvFade", 100000f);
            s_materials[kind] = m;
            return m;
        }

        // An additive shader: black adds nothing, so only the carving's mask lights up and the stone keeps its own look.
        // Only a shader whose name says it is additive is used; with none, the stone simply has no glow (test-s drew the
        // overlay with the portal sparks' gradient-mapped shader, which is not additive and covered the stones in black).
        private static Shader Additive()
        {
            if (s_looked) return s_shader;
            s_looked = true;
            foreach (string want in new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive" })
            {
                s_shader = Shader.Find(want);
                if (s_shader != null) break;
            }
            if (s_shader == null)
            {
                List<string> seen = new List<string>();
                foreach (Shader sh in Resources.FindObjectsOfTypeAll<Shader>())
                {
                    if (sh == null) continue;
                    string n = sh.name.ToLowerInvariant();
                    if (n.Contains("particle") || n.Contains("add")) seen.Add(sh.name);
                    if (s_shader == null && n.Contains("additive")) s_shader = sh;
                }
                Plugin.Log.LogInfo("Stones: particle shaders loaded: " + string.Join(", ", seen.ToArray()));
            }
            Plugin.Log.LogInfo("Stones: carving glow shader " + (s_shader != null ? s_shader.name : "none (no glow)"));
            return s_shader;
        }
    }

    // The network list: a wooden window with one button per stone, the hub first; the stone the player stands at is
    // marked. Esc or E closes it.
    internal static class WayWindow
    {
        private static GameObject s_window;
        private static float s_openedAt;

        internal static bool IsOpen => s_window != null && s_window.activeSelf;

        internal static void Open(List<Waystones.Entry> network, Vector3 here)
        {
            Close();
            if (GUIManager.CustomGUIFront == null)
            {
                return;
            }
            const float width = 420f, row = 44f, pad = 20f;
            int shown = Mathf.Min(network.Count, 14);
            float height = pad + 44f + shown * row + (network.Count > shown ? 30f : 0f) + pad;
            s_window = GUIManager.Instance.CreateWoodpanel(GUIManager.CustomGUIFront.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, width, height, false);
            s_window.name = "PotatoWright_StoneNetwork";
            GUIManager.Instance.CreateText(Localization.instance.Localize("$potatowright_way_title"), s_window.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -pad - 16f), GUIManager.Instance.AveriaSerifBold, 24, GUIManager.Instance.ValheimOrange, true, Color.black, width - pad * 2f, 34f, false)
                .GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
            Waystones.Entry hub = network[0];
            for (int i = 0; i < shown; i++)
            {
                Waystones.Entry e = network[i];
                bool atHere = Vector3.Distance(e.Position, here) < 0.5f;
                string label = Waystones.DisplayName(e, hub) + (atHere ? "  " + Localization.instance.Localize("$potatowright_way_here") : "");
                GameObject button = GUIManager.Instance.CreateButton(label, s_window.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -pad - 44f - i * row - row / 2f), width - pad * 2f, row - 6f);
                Button b = button.GetComponent<Button>();
                b.interactable = !atHere;
                Waystones.Entry target = e;
                b.onClick.AddListener(() =>
                {
                    Close();
                    if (Player.m_localPlayer != null)
                    {
                        Travel.Go(Player.m_localPlayer, target);
                    }
                });
            }
            if (network.Count > shown)
            {
                GUIManager.Instance.CreateText("+" + (network.Count - shown) + " " + Localization.instance.Localize("$potatowright_way_more"), s_window.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, pad + 12f), GUIManager.Instance.AveriaSerif, 16, GUIManager.Instance.ValheimBeige, true, Color.black, width - pad * 2f, 24f, false)
                    .GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
            }
            GUIManager.BlockInput(true);
            s_openedAt = Time.time;
        }

        internal static void Close()
        {
            if (s_window != null)
            {
                Object.Destroy(s_window);
                s_window = null;
                GUIManager.BlockInput(false);
            }
        }

        // Called every frame (Plugin.Update): Esc or E closes; so does dying or a gone player.
        internal static void Tick()
        {
            if (s_window == null)
            {
                return;
            }
            if (Player.m_localPlayer == null || Player.m_localPlayer.IsDead() ||
                (Time.time - s_openedAt > 0.3f && (ZInput.GetButtonDown("Use"))))
            {
                Close();
            }
        }
    }
}

namespace PotatoWright
{
    [HarmonyLib.HarmonyPatch]
    internal static class WaystoneHooks
    {
        // The server's answer and the ask need their RPCs on every peer, once the game's routed RPCs exist.
        [HarmonyLib.HarmonyPatch(typeof(Game), "Start")]
        [HarmonyLib.HarmonyPostfix]
        private static void Game_Start()
        {
            Waystones.RegisterRpcs();
        }

        // Esc with the network list open closes the list instead of opening the game menu.
        [HarmonyLib.HarmonyPatch(typeof(Menu), "Update")]
        [HarmonyLib.HarmonyPrefix]
        private static bool Menu_Update()
        {
            if (WayWindow.IsOpen && (ZInput.GetKeyDown(UnityEngine.KeyCode.Escape) || ZInput.GetButtonDown("JoyMenu")))
            {
                WayWindow.Close();
                return false;
            }
            return true;
        }
    }
}
