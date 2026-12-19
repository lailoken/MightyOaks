using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn;
using Jotunn.Utils;
using UnityEngine;
using System.Collections;

namespace MightyOaks
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class MightyOaksPlugin : BaseUnityPlugin
    {
        public const string PluginGUID = "com.lailoken.mightyoaks";
        public const string PluginName = "MightyOaks";
        public const string PluginVersion = "1.3.0";

        private static ConfigEntry<float> ChanceScaleOak;
        private static ConfigEntry<float> ChanceScaleAshlandsOaks;
        private static ConfigEntry<float> ChanceScalePlainsStoneColumns;
        private static ConfigEntry<float> ChanceScaleSwampAncientTrees;
        private static ConfigEntry<float> ChanceScaleMistlandsTrees;
        private static ConfigEntry<float> MinScale;
        private static ConfigEntry<float> MaxScale;
        private static ConfigEntry<float> ScaleExponent;
        private static ConfigEntry<bool> ScaleToughness;
        private static ConfigEntry<float> InvulnerabilityThreshold;
        private static ConfigEntry<bool> ScaleDrops;
        private static ConfigEntry<float> SpawnProtectionRadius;
        private static BepInEx.Logging.ManualLogSource _Logger;
        private static readonly int OakScaleFactorHash = GetStableHashCode("OakScaleFactor");
        // Set on logs, half-logs, stumps and fragments spawned from a scaled object so they inherit its drop multiplier.
        private static readonly int DropScaleHash = GetStableHashCode("MightyOaksDropScale");

        private static ConfigEntry<bool> LogVegetationCatalog;

        /// <summary>A config chance applied to a group of prefabs, optionally only in one biome
        /// (for prefabs shared between biomes, e.g. FirTree in Black Forest and Mountains).</summary>
        private sealed class ScaleCategory
        {
            public ConfigEntry<float> Chance;
            public string[] Prefabs;
            public Heightmap.Biome Biome; // None = any biome
        }

        private static readonly System.Collections.Generic.List<ScaleCategory> Categories = new System.Collections.Generic.List<ScaleCategory>();
        private static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<ScaleCategory>> CategoriesByPrefab = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<ScaleCategory>>();

        private static void AddCategory(ConfigEntry<float> chance, Heightmap.Biome biome, params string[] prefabs)
        {
            var cat = new ScaleCategory { Chance = chance, Prefabs = prefabs, Biome = biome };
            Categories.Add(cat);
            foreach (var prefab in prefabs)
            {
                if (!CategoriesByPrefab.TryGetValue(prefab, out var list))
                    CategoriesByPrefab[prefab] = list = new System.Collections.Generic.List<ScaleCategory>();
                list.Add(cat);
            }
        }

        // Server-side: kick clients that don't have MightyOaks (Jötunn only checks clients that have Jötunn)
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ZNetPeer, object> ValidatedPeers = new System.Runtime.CompilerServices.ConditionalWeakTable<ZNetPeer, object>();

        private void Awake()
        {
            _Logger = base.Logger;
            // Jötunn IsAdminOnly: server config is master. Jötunn syncs to clients on connect and when admins edit in-game (Configuration Manager etc.).
            var synced = new ConfigurationManagerAttributes { IsAdminOnly = true };
            var chanceRange = new AcceptableValueRange<float>(0f, 100f);
            const float scaleRangeMax = 20f;
            var scaleRange = new AcceptableValueRange<float>(0.1f, scaleRangeMax);
            var invulnRange = new AcceptableValueRange<float>(0f, scaleRangeMax + 1f);

            ChanceScaleOak = Config.Bind("Chances", "ChanceScaleOak", 15f, new ConfigDescription("Chance (0-100) to scale Oak trees. 0 = off.", chanceRange, synced));
            ChanceScaleAshlandsOaks = Config.Bind("Chances", "ChanceScaleAshlandsOaks", 5f, new ConfigDescription("Chance (0-100) to scale Ashlands burnt oaks. 0 = off.", chanceRange, synced));
            ChanceScalePlainsStoneColumns = Config.Bind("Chances", "ChanceScalePlainsStoneColumns", 0f, new ConfigDescription("Chance (0-100) to scale Plains stone columns. 0 = off.", chanceRange, synced));
            ChanceScaleSwampAncientTrees = Config.Bind("Chances", "ChanceScaleSwampAncientTrees", 0f, new ConfigDescription("Chance (0-100) to scale Swamp ancient trees. 0 = off.", chanceRange, synced));
            ChanceScaleMistlandsTrees = Config.Bind("Chances", "ChanceScaleMistlandsTrees", 0f, new ConfigDescription("Chance (0-100) to scale Mistlands trees (Yggdrasil shoots). 0 = off.", chanceRange, synced));
            // Newer categories: all off by default so existing worlds and servers are unchanged.
            // These trees grow in dense forests, so start with a low chance (around 1).
            const string dense = " Dense forest: start low (around 1). 0 = off.";
            var beech = Config.Bind("Chances", "ChanceScaleMeadowsBeech", 0f, new ConfigDescription("Chance (0-100) to scale Meadows beech trees (Beech1)." + dense, chanceRange, synced));
            var birchMeadows = Config.Bind("Chances", "ChanceScaleMeadowsBirch", 0f, new ConfigDescription("Chance (0-100) to scale birch trees growing in the Meadows." + dense, chanceRange, synced));
            var birchPlains = Config.Bind("Chances", "ChanceScalePlainsBirch", 0f, new ConfigDescription("Chance (0-100) to scale birch trees growing in the Plains." + dense, chanceRange, synced));
            var firBlackForest = Config.Bind("Chances", "ChanceScaleBlackForestFirs", 0f, new ConfigDescription("Chance (0-100) to scale fir trees (FirTree) growing in the Black Forest." + dense, chanceRange, synced));
            var pineBlackForest = Config.Bind("Chances", "ChanceScaleBlackForestPines", 0f, new ConfigDescription("Chance (0-100) to scale pine trees (Pinetree_01) growing in the Black Forest." + dense, chanceRange, synced));
            var firMountain = Config.Bind("Chances", "ChanceScaleMountainFirs", 0f, new ConfigDescription("Chance (0-100) to scale fir trees (FirTree) growing in the Mountains." + dense, chanceRange, synced));
            var swampTrees = Config.Bind("Chances", "ChanceScaleSwampTrees", 0f, new ConfigDescription("Chance (0-100) to scale the choppable Swamp trees that drop ancient bark (SwampTree1). Not the giant ones, see ChanceScaleSwampAncientTrees." + dense, chanceRange, synced));
            var timberStraight = Config.Bind("Chances", "ChanceScaleDeepNorthTimberStraight", 0f, new ConfigDescription("Chance (0-100) to scale Deep North straight timber pines (Pinetree_Snow)." + dense, chanceRange, synced));
            var timberBent = Config.Bind("Chances", "ChanceScaleDeepNorthTimberBent", 0f, new ConfigDescription("Chance (0-100) to scale Deep North bent timber pines (SnowFirTree, SnowFirTree 2)." + dense, chanceRange, synced));
            var timberDead = Config.Bind("Chances", "ChanceScaleDeepNorthTimberDead", 0f, new ConfigDescription("Chance (0-100) to scale Deep North dead timber pines (Pinetree_Snow_dead)." + dense, chanceRange, synced));
            var scorched = Config.Bind("Chances", "ChanceScaleAshlandsScorchedTrees", 0f, new ConfigDescription("Chance (0-100) to scale Ashlands scorched trees (AshlandsTree1, 3, 4, 5)." + dense, chanceRange, synced));

            AddCategory(ChanceScaleOak, Heightmap.Biome.None, "Oak1");
            AddCategory(ChanceScaleAshlandsOaks, Heightmap.Biome.None, "AshlandsTree6", "AshlandsTree6_big");
            AddCategory(ChanceScalePlainsStoneColumns, Heightmap.Biome.None, "HeathRockPillar", "HeathRockPillar_frac");
            AddCategory(ChanceScaleSwampAncientTrees, Heightmap.Biome.None, "SwampTree2", "SwampTree2_darkland");
            AddCategory(ChanceScaleMistlandsTrees, Heightmap.Biome.None, "YggaShoot1", "YggaShoot2", "YggaShoot3");
            AddCategory(beech, Heightmap.Biome.None, "Beech1");
            AddCategory(birchMeadows, Heightmap.Biome.Meadows, "Birch1", "Birch2", "Birch1_aut", "Birch2_aut");
            AddCategory(birchPlains, Heightmap.Biome.Plains, "Birch1", "Birch2", "Birch1_aut", "Birch2_aut");
            AddCategory(firBlackForest, Heightmap.Biome.BlackForest, "FirTree");
            AddCategory(pineBlackForest, Heightmap.Biome.BlackForest, "Pinetree_01");
            AddCategory(firMountain, Heightmap.Biome.Mountain, "FirTree");
            AddCategory(scorched, Heightmap.Biome.None, "AshlandsTree1", "AshlandsTree3", "AshlandsTree4", "AshlandsTree5");
            AddCategory(swampTrees, Heightmap.Biome.None, "SwampTree1");
            AddCategory(timberStraight, Heightmap.Biome.None, "Pinetree_Snow");
            AddCategory(timberBent, Heightmap.Biome.None, "SnowFirTree", "SnowFirTree 2");
            AddCategory(timberDead, Heightmap.Biome.None, "Pinetree_Snow_dead");

            LogVegetationCatalog = Config.Bind("Debug", "LogVegetationCatalog", false, "If true, logs every world-generation vegetation entry (prefab, biome, size, components) when a world loads. For finding prefab names.");

            MinScale = Config.Bind("General", "MinScale", 1f, new ConfigDescription("Minimum scale factor.", scaleRange, synced));
            MaxScale = Config.Bind("General", "MaxScale", 10f, new ConfigDescription("Maximum scale factor.", scaleRange, synced));
            ScaleExponent = Config.Bind("General", "ScaleExponent", 3.0f, new ConfigDescription("Exponent for scale distribution. 1.0 is linear (uniform). Higher values (e.g. 2.0, 3.0) make large trees rarer.", scaleRange, synced));
            ScaleToughness = Config.Bind("General", "ScaleToughness", true, new ConfigDescription("If true, scales the tree's health/toughness along with its size.", null, synced));
            ScaleDrops = Config.Bind("General", "ScaleDrops", true, new ConfigDescription("If true, a scaled object that can be broken drops more resources, linearly with its scale (1.5x tall = 1.5x drops). Also applies to the logs, half-logs and stump it leaves behind.", null, synced));
            InvulnerabilityThreshold = Config.Bind("General", "InvulnerabilityThreshold", 2.0f, new ConfigDescription("Scale threshold above which trees become invulnerable. Set to max to disable.", invulnRange, synced));
            SpawnProtectionRadius = Config.Bind("General", "SpawnProtectionRadius", 300f, new ConfigDescription("Radius from world center (spawn) where no giant oaks spawn. Default 300 keeps spawn area clear (beyond ~180m render). Set 0 to allow everywhere.", null, synced));

            Harmony.CreateAndPatchAll(System.Reflection.Assembly.GetExecutingAssembly(), PluginGUID);
        }

        [HarmonyPatch(typeof(ZNet), "OnNewConnection")]
        static class ZNet_OnNewConnection_Patch
        {
            static void Postfix(ZNet __instance, ZNetPeer peer)
            {
                peer.m_rpc.Register<string>("MightyOaks_VersionCheck", RPC_MightyOaks_VersionCheck);

                if (!__instance.IsServer())
                {
                    // Client: send only our version (for allow/kick). Config is never sent by client; server is master and pushes config to us.
                    peer.m_rpc.Invoke("MightyOaks_VersionCheck", PluginVersion);
                }
                else
                {
                    // Server: client must prove they have the mod within timeout or we kick
                    __instance.StartCoroutine(VerifyPeerHasMod(peer));
                }
            }
        }

        private static IEnumerator VerifyPeerHasMod(ZNetPeer peer)
        {
            yield return new WaitForSeconds(10f);
            if (peer.m_socket.IsConnected() && !ValidatedPeers.TryGetValue(peer, out _))
            {
                _Logger.LogWarning($"Peer {peer.m_uid} did not send MightyOaks version (missing mod?). Kicking.");
                ZNet.instance.Disconnect(peer);
            }
        }

        private static void RPC_MightyOaks_VersionCheck(ZRpc rpc, string clientVersion)
        {
            if (!ZNet.instance.IsServer()) return;

            ZNetPeer peer = null;
            foreach (var p in ZNet.instance.GetPeers())
                if (p.m_rpc == rpc) { peer = p; break; }

            if (peer == null)
            {
                _Logger.LogWarning("Received MightyOaks version check from unknown peer.");
                return;
            }

            if (!IsVersionCompatible(clientVersion, PluginVersion))
            {
                _Logger.LogWarning($"Peer {peer.m_uid} has incompatible MightyOaks version {clientVersion} (server: {PluginVersion}). Kicking.");
                ZNet.instance.Disconnect(peer);
                return;
            }

            if (!ValidatedPeers.TryGetValue(peer, out _))
                ValidatedPeers.Add(peer, null);
        }

        private static bool IsVersionCompatible(string v1, string v2)
        {
            try
            {
                var ver1 = new System.Version(v1);
                var ver2 = new System.Version(v2);
                return ver1.Major == ver2.Major && ver1.Minor == ver2.Minor;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Valheim's former StringExtensionMethods.GetStableHashCode (removed in 1.0).</summary>
        private static int GetStableHashCode(string str)
        {
            unchecked
            {
                int hash1 = 5381;
                int hash2 = hash1;
                for (int i = 0; i < str.Length && str[i] != '\0'; i += 2)
                {
                    hash1 = ((hash1 << 5) + hash1) ^ str[i];
                    if (i == str.Length - 1 || str[i + 1] == '\0')
                        break;
                    hash2 = ((hash2 << 5) + hash2) ^ str[i + 1];
                }
                return hash1 + (hash2 * 1566083941);
            }
        }

        private static int GetWorldSeed()
        {
            if (WorldGenerator.instance != null)
            {
                var world = Traverse.Create(WorldGenerator.instance).Field("m_world").GetValue<World>();
                if (world != null) return world.m_seed;
            }
            if (ZNet.instance != null)
            {
                var world = Traverse.Create(ZNet.instance).Field("m_world").GetValue<World>();
                if (world != null) return world.m_seed;
            }
            return 0;
        }

        /// <summary>Description of who is writing the oak scale: "server" when server; when client is owner, the client's player name.</summary>
        private static string GetOakWriteOwnerDescription()
        {
            if (ZNet.instance == null) return "?";
            if (ZNet.instance.IsServer()) return "server";
            var name = TryGetLocalPlayerName();
            return string.IsNullOrEmpty(name) ? "client" : name;
        }

        private static string TryGetLocalPlayerName()
        {
            try
            {
                var playerType = typeof(Player);
                var t = Traverse.Create(playerType);
                var localPlayer = t.Field("m_localPlayer").GetValue() ?? t.Field("s_localPlayer").GetValue();
                if (localPlayer == null) return null;
                var name = Traverse.Create(localPlayer).Method("GetPlayerName").GetValue<string>();
                if (!string.IsNullOrEmpty(name)) return name;
                var game = Game.instance;
                if (game != null)
                {
                    var profile = Traverse.Create(game).Method("GetPlayerProfile").GetValue();
                    if (profile != null)
                    {
                        var profileName = Traverse.Create(profile).Method("GetName").GetValue<string>();
                        if (!string.IsNullOrEmpty(profileName)) return profileName;
                    }
                }
                return null;
            }
            catch { return null; }
        }

        private static string GetTreePrefabName(ZNetView view)
        {
            if (!view || !view.IsValid()) return "";
            var zdo = view.GetZDO();
            if (zdo != null && ZNetScene.instance != null)
            {
                var prefab = ZNetScene.instance.GetPrefab(zdo.GetPrefab());
                if (prefab) return prefab.name;
            }
            return view.gameObject.name.Replace("(Clone)", "");
        }

        private static bool IsScalableTree(ZNetView view, out string prefabName, out float chance)
        {
            prefabName = GetTreePrefabName(view);
            chance = 0f;
            if (string.IsNullOrEmpty(prefabName)) return false;
            if (!CategoriesByPrefab.TryGetValue(prefabName, out var cats)) return false;

            Heightmap.Biome biome = Heightmap.Biome.None;
            bool biomeKnown = false;
            foreach (var cat in cats)
            {
                if (cat.Chance.Value <= 0f) continue;
                if (cat.Biome != Heightmap.Biome.None)
                {
                    if (!biomeKnown)
                    {
                        // Deterministic from the world seed, so server and clients agree.
                        if (WorldGenerator.instance == null) return false;
                        biome = WorldGenerator.instance.GetBiome(view.transform.position);
                        biomeKnown = true;
                    }
                    if (biome != cat.Biome) continue;
                }
                chance = cat.Chance.Value;
                return true;
            }
            return false;
        }

        private static float ComputeScale(Vector3 pos, int worldSeed, float scalingChance)
        {
            if (worldSeed == 0 || scalingChance <= 0f) return 1f;
            float radius = SpawnProtectionRadius.Value;
            if (radius > 0f)
            {
                float distSq = pos.x * pos.x + pos.z * pos.z;
                if (distSq < radius * radius) return 1f;
            }
            int treeSeed = worldSeed + (int)(pos.x * 1000) + (int)(pos.z * 1000);
            var oldState = Random.state;
            Random.InitState(treeSeed);
            float computedScale = 1f;
            if (Random.Range(0f, 100f) <= scalingChance)
            {
                float randomT = Random.value;
                float biasedT = Mathf.Pow(randomT, ScaleExponent.Value);
                computedScale = Mathf.Lerp(MinScale.Value, MaxScale.Value, biasedT);
            }
            Random.state = oldState;
            return computedScale;
        }

        [HarmonyPatch(typeof(ZNetView), "Awake")]
        static class ZNetView_Awake_Patch
        {
            static void Postfix(ZNetView __instance)
            {
                if (!__instance || !__instance.IsValid()) return;

                ZDO zdo = __instance.GetZDO();
                if (zdo == null) return;
                if (!IsScalableTree(__instance, out string prefabName, out float scalingChance)) return;

                float currentScale = zdo.GetFloat(OakScaleFactorHash, 0f);
                if (currentScale > 0.1f)
                {
                    ApplyScale(__instance, currentScale);
                    return;
                }

                int seedNow = GetWorldSeed();
                float scale = ComputeScale(__instance.transform.position, seedNow, scalingChance);
                bool haveValidSeed = seedNow != 0;

                if (zdo.IsOwner())
                {
                    if (haveValidSeed)
                    {
                        zdo.Set(OakScaleFactorHash, scale);
                        ApplyScale(__instance, scale);
                        _Logger?.LogInfo($"[MightyOaks] {prefabName} scale written pos={__instance.transform.position} scale={scale:F2} seed={seedNow} owner={GetOakWriteOwnerDescription()}");
                    }
                    else
                    {
                        ApplyScale(__instance, scale);
                        _Logger?.LogInfo($"[MightyOaks] {prefabName} no-write (seed not ready) pos={__instance.transform.position} scale={scale:F2} seed={seedNow} owner={GetOakWriteOwnerDescription()} -> reapply next frame");
                        if (__instance != null && __instance.gameObject != null)
                            __instance.StartCoroutine(ReapplyScaleWhenSeedReady(__instance));
                    }
                }
                else
                {
                    ApplyScale(__instance, scale);
                    if (!haveValidSeed && __instance != null && __instance.gameObject != null)
                        __instance.StartCoroutine(ReapplyScaleWhenSeedReady(__instance));
                }
            }
        }

        private static IEnumerator ReapplyScaleWhenSeedReady(ZNetView view)
        {
            yield return null;
            if (view == null || !view.IsValid()) yield break;
            ZDO zdo = view.GetZDO();
            if (zdo == null) yield break;
            if (!IsScalableTree(view, out string prefabName, out float scalingChance)) yield break;
            if (zdo.GetFloat(OakScaleFactorHash, 0f) > 0.1f) yield break;
            int seed = GetWorldSeed();
            if (seed == 0) yield break;
            float scale = ComputeScale(view.transform.position, seed, scalingChance);
            ApplyScale(view, scale);
            if (zdo.IsOwner())
            {
                zdo.Set(OakScaleFactorHash, scale);
                _Logger?.LogInfo($"[MightyOaks] {prefabName} reapply scale written pos={view.transform.position} scale={scale:F2} seed={seed} owner={GetOakWriteOwnerDescription()}");
            }
        }

        /// <summary>Marks an instance MightyOaks has scaled: remembers the scale so it can be re-applied
        /// when Valheim resizes the object, and makes sure health/invulnerability are applied once.</summary>
        private sealed class ScaledMarker : MonoBehaviour
        {
            public float Scale;
        }

        private static void ApplyScale(ZNetView view, float scale)
        {
            if (scale <= 1.01f) return;

            view.transform.localScale = Vector3.one * scale;
            var marker = view.GetComponent<ScaledMarker>();
            if (marker)
            {
                marker.Scale = scale;
                return; // stats already applied to this instance
            }
            view.gameObject.AddComponent<ScaledMarker>().Scale = scale;

            var dest = view.GetComponent<Destructible>();
            var tree = view.GetComponent<TreeBase>();
            if (ScaleToughness.Value)
            {
                if (dest) dest.m_health *= (scale * scale);
                if (tree) tree.m_health *= (scale * scale);
            }
            if (InvulnerabilityThreshold.Value > 0f && scale >= InvulnerabilityThreshold.Value)
            {
                if (dest)
                {
                    dest.m_minToolTier = 1000;
                    dest.m_damages.m_chop = HitData.DamageModifier.Immune;
                    dest.m_damages.m_pickaxe = HitData.DamageModifier.Immune;
                }
                if (tree)
                {
                    tree.m_minToolTier = 1000;
                    tree.m_damageModifiers.m_chop = HitData.DamageModifier.Immune;
                    tree.m_damageModifiers.m_pickaxe = HitData.DamageModifier.Immune;
                }
            }
        }

        // ---- Drop scaling -------------------------------------------------------------
        // While a scaled object is being destroyed, _dropScale holds its scale. Every DropTable roll
        // made inside that call is multiplied, and every child spawned with SetLocalScale (log, stub,
        // half-log, rock fragments) is tagged so its own drops scale the same way later.

        private static float _dropScale = 1f;

        private static float GetDropScale(Component c)
        {
            if (ScaleDrops == null || !ScaleDrops.Value || !c) return 1f;
            var nview = c.GetComponent<ZNetView>();
            if (!nview || !nview.IsValid()) return 1f;
            var zdo = nview.GetZDO();
            float s = zdo.GetFloat(OakScaleFactorHash, 0f);
            if (s <= 1.01f) s = zdo.GetFloat(DropScaleHash, 0f);
            return s > 1.01f ? s : 1f;
        }

        private static void EnterDropScope(Component c, out float previous)
        {
            previous = _dropScale;
            _dropScale = GetDropScale(c);
        }

        [HarmonyPatch(typeof(TreeBase), "RPC_Damage")]
        static class TreeBase_RPC_Damage_Patch
        {
            static void Prefix(TreeBase __instance, out float __state) => EnterDropScope(__instance, out __state);
            static void Finalizer(float __state) => _dropScale = __state;
        }

        [HarmonyPatch(typeof(TreeLog), "Destroy", new[] { typeof(HitData), typeof(bool) })]
        static class TreeLog_Destroy_Patch
        {
            static void Prefix(TreeLog __instance, out float __state) => EnterDropScope(__instance, out __state);
            static void Finalizer(float __state) => _dropScale = __state;
        }

        // Covers DropOnDestroyed (stumps, pillars) via m_onDestroyed, and m_spawnWhenDestroyed fragments.
        [HarmonyPatch(typeof(Destructible), "Destroy", new[] { typeof(HitData) })]
        static class Destructible_Destroy_Patch
        {
            static void Prefix(Destructible __instance, out float __state) => EnterDropScope(__instance, out __state);
            static void Finalizer(float __state) => _dropScale = __state;
        }

        [HarmonyPatch(typeof(MineRock5), "DamageArea")]
        static class MineRock5_DamageArea_Patch
        {
            static void Prefix(MineRock5 __instance, out float __state) => EnterDropScope(__instance, out __state);
            static void Finalizer(float __state) => _dropScale = __state;
        }

        [HarmonyPatch(typeof(ZNetView), "SetLocalScale")]
        static class ZNetView_SetLocalScale_Patch
        {
            static void Postfix(ZNetView __instance)
            {
                if (!__instance) return;

                // ZoneSystem.PlaceVegetation instantiates a tree (our Awake postfix scales it) and then calls
                // SetLocalScale with the vanilla random scale, which used to undo ours on freshly generated
                // zones until they were reloaded. Put our scale back.
                var marker = __instance.GetComponent<ScaledMarker>();
                if (marker && Mathf.Abs(__instance.transform.localScale.x - marker.Scale) > 0.001f)
                    __instance.transform.localScale = Vector3.one * marker.Scale;

                if (_dropScale <= 1.01f || !__instance.IsValid() || !__instance.IsOwner()) return;
                __instance.GetZDO().Set(DropScaleHash, _dropScale);
            }
        }

        // ---- Debug: vegetation catalog ----------------------------------------------------

        [HarmonyPatch(typeof(ZoneSystem), "Start")]
        static class ZoneSystem_Start_Patch
        {
            static void Postfix(ZoneSystem __instance)
            {
                if (LogVegetationCatalog == null || !LogVegetationCatalog.Value) return;
                var seen = new System.Collections.Generic.HashSet<string>();
                foreach (var veg in __instance.m_vegetation)
                {
                    if (veg == null || !veg.m_prefab) continue;
                    var go = veg.m_prefab;
                    var tree = go.GetComponent<TreeBase>();
                    var dest = go.GetComponent<Destructible>();
                    var rock = go.GetComponent<MineRock>();
                    var rock5 = go.GetComponent<MineRock5>();
                    if (!tree && !dest && !rock && !rock5) continue;

                    // Size from the meshes, in prefab space (prefabs are not instantiated, so no renderer bounds).
                    var b = new Bounds();
                    bool any = false;
                    var meshes = new System.Collections.Generic.List<string>();
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (!mf.sharedMesh) continue;
                        if (meshes.Count < 4) meshes.Add(mf.sharedMesh.name);
                        var mb = mf.sharedMesh.bounds;
                        var m = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                        var c = m.MultiplyPoint3x4(mb.center);
                        var e = m.MultiplyVector(mb.extents);
                        var wb = new Bounds(c, new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z)) * 2f);
                        if (!any) { b = wb; any = true; } else b.Encapsulate(wb);
                    }
                    string kind = tree ? $"TreeBase hp={tree.m_health} tier={tree.m_minToolTier}"
                        : dest ? $"Destructible hp={dest.m_health} tier={dest.m_minToolTier} type={dest.m_destructibleType}"
                        : rock ? $"MineRock hp={rock.m_health}" : $"MineRock5 hp={rock5.m_health}";
                    string key = $"{go.name}|{veg.m_biome}";
                    if (!seen.Add(key)) continue;
                    _Logger.LogInfo($"[MightyOaks] VEG prefab={go.name} entry=\"{veg.m_name}\" biome={veg.m_biome} enabled={veg.m_enable} " +
                        $"scale={veg.m_scaleMin:F2}-{veg.m_scaleMax:F2} max={veg.m_max} {kind} " +
                        $"size={b.size.x:F1}x{b.size.y:F1}x{b.size.z:F1} offset={b.center.x:F1},{b.center.z:F1} meshes={string.Join(",", meshes)} " +
                        $"mightyOaks={(CategoriesByPrefab.ContainsKey(go.name) ? "yes" : "no")}");
                }
            }
        }

        // Only the public overload: it calls the private GetDropList(int), which must not be scaled twice.
        [HarmonyPatch(typeof(DropTable), "GetDropList", new System.Type[0])]
        static class DropTable_GetDropList_Patch
        {
            static void Postfix(System.Collections.Generic.List<GameObject> __result)
            {
                if (_dropScale <= 1.01f || __result == null || __result.Count == 0) return;
                int original = __result.Count;
                // Linear: the list holds one entry per item, so scale its length. The fractional part is
                // rolled, so the average is exact (e.g. 10 wood at 1.45x -> 14 or 15, averaging 14.5).
                float target = original * _dropScale;
                int count = Mathf.FloorToInt(target);
                if (Random.value < target - count) count++;
                for (int i = original; i < count; i++)
                    __result.Add(__result[i % original]);
            }
        }
    }
}
