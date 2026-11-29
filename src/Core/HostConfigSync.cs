using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using RaftQoL.Ui;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace RaftQoL.Core
{
    // Syncs gameplay & balance QoL settings from the host to connected clients who also run Raft QoL,
    // without disturbing vanilla players or overwriting the client's personal UI/keybind/language settings.
    internal static class HostConfigSync
    {
        private const short MsgHelloCode = 30101;
        private const short MsgConfigCode = 30102;
        private const Messages MsgHello = (Messages)MsgHelloCode;
        private const Messages MsgConfig = (Messages)MsgConfigCode;

        private static Harmony harmony;
        private static ConfigFile config;
        private static bool initialized;

        private static readonly HashSet<Network_UserId> syncedClients = new HashSet<Network_UserId>();
        private static readonly Dictionary<ConfigEntryBase, object> savedLocalValues = new Dictionary<ConfigEntryBase, object>();
        private static readonly Dictionary<ConfigDefinition, ConfigEntryBase> syncableEntries = new Dictionary<ConfigDefinition, ConfigEntryBase>();

        private static bool helloSentForWorld;
        private static float helloRetryAt;
        private static bool hostPushPending;
        private static float hostPushAt;
        private static bool applyingRemote;
        private static bool shownSyncToast;

        internal static void Init(ConfigFile file)
        {
            if (initialized) return;
            initialized = true;
            config = file;
            CollectSyncableEntries();

            if (config != null)
                config.SettingChanged += OnLocalSettingChanged;

            harmony = new Harmony($"{Plugin.Guid}.hostsync");
            harmony.CreateClassProcessor(typeof(DeserializePatch)).Patch();
            harmony.CreateClassProcessor(typeof(HandleMessagePatch)).Patch();
        }

        internal static void Shutdown()
        {
            if (!initialized) return;
            initialized = false;

            RestoreClientSettings();

            if (config != null)
                config.SettingChanged -= OnLocalSettingChanged;

            if (harmony != null)
            {
                foreach (var method in harmony.GetPatchedMethods())
                    harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id);
                harmony = null;
            }

            syncedClients.Clear();
            syncableEntries.Clear();
            config = null;
            helloSentForWorld = false;
            hostPushPending = false;
            shownSyncToast = false;
        }

        internal static void OnWorldLoaded()
        {
            syncedClients.Clear();
            helloSentForWorld = false;
            helloRetryAt = 0f;
            hostPushPending = false;
            shownSyncToast = false;
        }

        internal static void OnWorldUnloaded()
        {
            RestoreClientSettings();
            syncedClients.Clear();
            helloSentForWorld = false;
            hostPushPending = false;
            shownSyncToast = false;
        }

        internal static void Update()
        {
            if (!initialized || !Game.InWorld) return;
            var player = Game.LocalPlayer;
            if (player == null || player.Network == null) return;

            if (!Raft_Network.IsHost)
            {
                if (!helloSentForWorld && Time.unscaledTime >= helloRetryAt)
                {
                    if (TrySendHello(player))
                        helloSentForWorld = true;
                    else
                        helloRetryAt = Time.unscaledTime + 1f;
                }
                return;
            }

            if (hostPushPending && Time.unscaledTime >= hostPushAt)
            {
                hostPushPending = false;
                if (syncedClients.Count > 0)
                {
                    string payload = BuildPayload();
                    foreach (var clientId in syncedClients)
                        SendTo(player.Network, clientId, MsgConfig, payload);
                }
            }
        }

        private static void CollectSyncableEntries()
        {
            syncableEntries.Clear();
            if (config == null) return;

            var gameplaySections = new HashSet<string>(StringComparer.Ordinal);
            foreach (var feature in Feature.All)
            {
                if (feature.Module == "HUD" || feature.Module == "Dev") continue;
                gameplaySections.Add(feature.Section);
            }

            foreach (var pair in config)
            {
                var entry = pair.Value;
                var def = pair.Key;
                if (!gameplaySections.Contains(def.Section)) continue;
                if (entry.SettingType == typeof(KeyboardShortcut)) continue;
                if (string.Equals(def.Key, "Show summary", StringComparison.Ordinal)) continue;
                syncableEntries[def] = entry;
            }
        }

        private static void OnLocalSettingChanged(object sender, SettingChangedEventArgs args)
        {
            if (!initialized || applyingRemote || !Game.InWorld || !Raft_Network.IsHost) return;
            if (args?.ChangedSetting == null) return;
            if (!syncableEntries.ContainsKey(args.ChangedSetting.Definition)) return;
            if (syncedClients.Count == 0) return;

            hostPushPending = true;
            hostPushAt = Time.unscaledTime + 0.15f;
        }

        private static bool TrySendHello(Network_Player player)
        {
            var network = player.Network;
            var hostId = network.HostID;
            if (hostId == null || !hostId.IsValid()) return false;
            SendTo(network, hostId, MsgHello, Plugin.Version);
            return true;
        }

        private static void SendTo(Raft_Network network, Network_UserId target, Messages type, string payload)
        {
            if (network == null || target == null || !target.IsValid()) return;
            try
            {
                network.SendP2P(target, new QoLSyncMessage(type, payload), EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"HostConfigSync send failed: {e.Message}");
            }
        }

        private static string BuildPayload()
        {
            var sb = new StringBuilder(512);
            foreach (var pair in syncableEntries)
            {
                sb.Append(pair.Key.Section)
                  .Append('\t')
                  .Append(pair.Key.Key)
                  .Append('\t')
                  .Append(pair.Value.GetSerializedValue())
                  .Append('\n');
            }
            return sb.ToString();
        }

        private static void OnReceive(QoLSyncMessage msg, Network_UserId remoteId)
        {
            if (!initialized || !Game.InWorld) return;

            if (msg.Type == MsgHello)
            {
                if (!Raft_Network.IsHost || remoteId == null || !remoteId.IsValid()) return;
                syncedClients.Add(remoteId);
                var player = Game.LocalPlayer;
                if (player != null && player.Network != null)
                    SendTo(player.Network, remoteId, MsgConfig, BuildPayload());
                return;
            }

            if (msg.Type == MsgConfig)
            {
                if (Raft_Network.IsHost) return;
                ApplyRemotePayload(msg.Payload);
            }
        }

        private static void ApplyRemotePayload(string payload)
        {
            if (string.IsNullOrEmpty(payload) || config == null) return;

            bool saveBefore = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            Presets.Suspended = true;
            applyingRemote = true;
            int applied = 0;

            try
            {
                var lines = payload.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    var parts = lines[i].Split(new[] { '\t' }, 3);
                    if (parts.Length < 3) continue;
                    var def = new ConfigDefinition(parts[0], parts[1]);
                    ConfigEntryBase entry;
                    if (!syncableEntries.TryGetValue(def, out entry)) continue;

                    if (!savedLocalValues.ContainsKey(entry))
                        savedLocalValues[entry] = entry.BoxedValue;

                    entry.SetSerializedValue(parts[2]);
                    applied++;
                }
            }
            finally
            {
                applyingRemote = false;
                Presets.Suspended = false;
                config.SaveOnConfigSet = saveBefore;
            }

            if (applied > 0 && !shownSyncToast)
            {
                shownSyncToast = true;
                Toast.Show(Locale.T("toast.sync.applied", "Synced QoL gameplay settings from host"));
            }
        }

        private static void RestoreClientSettings()
        {
            if (savedLocalValues.Count == 0 || config == null)
            {
                savedLocalValues.Clear();
                return;
            }

            bool saveBefore = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            Presets.Suspended = true;
            applyingRemote = true;

            try
            {
                foreach (var pair in savedLocalValues)
                    pair.Key.BoxedValue = pair.Value;
                savedLocalValues.Clear();
            }
            finally
            {
                applyingRemote = false;
                Presets.Suspended = false;
                config.SaveOnConfigSet = saveBefore;
            }
            Presets.Reconcile();
        }

        private sealed class QoLSyncMessage : Message
        {
            public string Payload;

            public QoLSyncMessage(Messages type, string payload)
            {
                t = (short)type;
                Payload = payload ?? "";
            }

            public override void SerializeFast(FastBufferWriter writer)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(Payload ?? "");
                int needed = 6 + bytes.Length;
                if (!writer.TryBeginWrite(needed))
                    return;

                writer.WriteValueSafe(t);
                writer.WriteValueSafe(bytes.Length);
                if (bytes.Length > 0)
                    writer.WriteBytesSafe(bytes, bytes.Length, 0);
            }
        }

        [HarmonyPatch]
        private static class DeserializePatch
        {
            private static MethodBase TargetMethod() =>
                typeof(FastMessageDeserializer).GetMethod("DeserializeMessage").MakeGenericMethod(typeof(Message));

            private static bool Prefix(FastBufferReader reader, ref Message __result)
            {
                int startPos = reader.Position;
                if (reader.Length - startPos < 2 || !reader.TryBeginRead(2))
                    return true;

                short rawType;
                reader.ReadValueSafe(out rawType);
                if (rawType != MsgHelloCode && rawType != MsgConfigCode)
                {
                    reader.Seek(startPos);
                    return true;
                }

                if (!reader.TryBeginRead(4))
                {
                    reader.Seek(startPos);
                    return true;
                }

                int len;
                reader.ReadValueSafe(out len);
                if (len < 0 || len > 1024 * 1024 || !reader.TryBeginRead(len))
                {
                    reader.Seek(startPos);
                    return true;
                }

                string payload = "";
                if (len > 0)
                {
                    byte[] bytes = new byte[len];
                    reader.ReadBytesSafe(ref bytes, len, 0);
                    payload = Encoding.UTF8.GetString(bytes);
                }

                __result = new QoLSyncMessage((Messages)rawType, payload);
                return false;
            }
        }

        [HarmonyPatch(typeof(Raft_Network), nameof(Raft_Network.HandleMessage))]
        private static class HandleMessagePatch
        {
            private static bool Prefix(Message message, Network_UserId remoteID)
            {
                var syncMsg = message as QoLSyncMessage;
                if (syncMsg == null) return true;
                OnReceive(syncMsg, remoteID);
                return false;
            }
        }
    }
}
