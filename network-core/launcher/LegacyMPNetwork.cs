using System;
using System.Runtime.InteropServices;
using System.Text;

namespace LegacyMP.Network
{
    // .NET Framework 4.0-compatible UTF-8 P/Invoke bridge.
    internal static class Native
    {
        private const string Dll = "LegacyMP.Network.dll";

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr LM_GetVersion();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_Initialize();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_Start();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern void LM_Stop();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_Listen(IntPtr address);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_Connect(IntPtr address, IntPtr expectedUserId);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_SendMessage(IntPtr peerId, IntPtr messageType, IntPtr payloadJson);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr LM_DiscoverPublicUDP(IntPtr stunServer);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr LM_GetUDPAddress();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_SendGameDatagram(IntPtr peerId, [In] byte[] data, int length);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_GetPeerCount();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_RequestFriend(IntPtr peerId, IntPtr displayName, IntPtr message);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_AcceptFriend(IntPtr peerId);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_RejectFriend(IntPtr peerId);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_PublishPresence(int online);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr LM_GetFriendsJson();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr LM_GetPendingFriendRequestsJson();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr LM_CreateLobby(IntPtr gameVersion, int playerLimit, int requiresApproval);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_InviteToLobby(IntPtr peerId);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_RequestLobbyJoin(IntPtr hostId, IntPtr lobbyId);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int LM_ApproveLobbyJoin(IntPtr peerId);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern void LM_LeaveLobby();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr LM_GetStatus();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr LM_GetNextEvent();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr LM_GetNextTransportEvent();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr LM_GetNextSocialEvent();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern void LM_FreeString(IntPtr value);

        internal sealed class Utf8String : IDisposable
        {
            public IntPtr Pointer { get; private set; }
            public Utf8String(string value)
            {
                byte[] bytes = Encoding.UTF8.GetBytes((value ?? String.Empty) + "\0");
                Pointer = Marshal.AllocHGlobal(bytes.Length);
                Marshal.Copy(bytes, 0, Pointer, bytes.Length);
            }
            public void Dispose()
            {
                if (Pointer != IntPtr.Zero) { Marshal.FreeHGlobal(Pointer); Pointer = IntPtr.Zero; }
            }
        }

        internal static string GetVersion() { return TakeString(LM_GetVersion()); }
        internal static string GetStatusJson() { return TakeString(LM_GetStatus()); }
        internal static string GetUDPAddress() { return TakeString(LM_GetUDPAddress()); }
        internal static string GetFriendsJson() { return TakeString(LM_GetFriendsJson()); }
        internal static string GetPendingFriendRequestsJson() { return TakeString(LM_GetPendingFriendRequestsJson()); }
        internal static string GetNextEventJson() { return TakeString(LM_GetNextEvent()); }
        internal static string GetNextTransportEventJson() { return TakeString(LM_GetNextTransportEvent()); }
        internal static string GetNextSocialEventJson() { return TakeString(LM_GetNextSocialEvent()); }

        internal static string CreateLobbyJson(string version, int limit, bool approval)
        {
            using (Utf8String value = new Utf8String(version)) return TakeString(LM_CreateLobby(value.Pointer, limit, approval ? 1 : 0));
        }

        internal static string DiscoverPublicUDP(string server)
        {
            using (Utf8String value = new Utf8String(server)) return TakeString(LM_DiscoverPublicUDP(value.Pointer));
        }

        private static string TakeString(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return null;
            try
            {
                int length = 0;
                while (Marshal.ReadByte(ptr, length) != 0) length++;
                byte[] bytes = new byte[length];
                Marshal.Copy(ptr, bytes, 0, length);
                return Encoding.UTF8.GetString(bytes);
            }
            finally { LM_FreeString(ptr); }
        }
    }

    public sealed class LegacyMPNetworkSession : IDisposable
    {
        private bool started;
        public void Start()
        {
            if (Native.LM_Initialize() != 0) throw new InvalidOperationException("Network identity initialization failed.");
            if (Native.LM_Start() != 0) throw new InvalidOperationException("Network core start failed.");
            started = true;
        }
        public string Version { get { return Native.GetVersion(); } }
        public string GetStatusJson() { return Native.GetStatusJson(); }
        public string GetUDPAddress() { return Native.GetUDPAddress(); }
        public string DiscoverPublicUDP(string stunServer) { return Native.DiscoverPublicUDP(stunServer); }
        public string PollEventJson() { return Native.GetNextEventJson(); }
        public string PollTransportEventJson() { return Native.GetNextTransportEventJson(); }
        public string PollSocialEventJson() { return Native.GetNextSocialEventJson(); }
        public void RequestFriend(string peerId, string displayName, string message)
        {
            using (Native.Utf8String a = new Native.Utf8String(peerId))
            using (Native.Utf8String b = new Native.Utf8String(displayName))
            using (Native.Utf8String c = new Native.Utf8String(message)) Check(Native.LM_RequestFriend(a.Pointer, b.Pointer, c.Pointer), "Friend request failed");
        }
        public void AcceptFriend(string peerId) { using (Native.Utf8String a = new Native.Utf8String(peerId)) Check(Native.LM_AcceptFriend(a.Pointer), "Friend acceptance failed"); }
        public void RejectFriend(string peerId) { using (Native.Utf8String a = new Native.Utf8String(peerId)) Check(Native.LM_RejectFriend(a.Pointer), "Friend rejection failed"); }
        public void PublishPresence(bool online) { Check(Native.LM_PublishPresence(online ? 1 : 0), "Presence publish failed"); }
        public string GetFriendsJson() { return Native.GetFriendsJson(); }
        public string GetPendingFriendRequestsJson() { return Native.GetPendingFriendRequestsJson(); }
        public string CreateLobby(string gameVersion, int playerLimit, bool requiresApproval) { return Native.CreateLobbyJson(gameVersion, playerLimit, requiresApproval); }
        public void InviteToLobby(string peerId) { using (Native.Utf8String a = new Native.Utf8String(peerId)) Check(Native.LM_InviteToLobby(a.Pointer), "Lobby invite failed"); }
        public void RequestLobbyJoin(string hostId, string lobbyId)
        {
            using (Native.Utf8String a = new Native.Utf8String(hostId))
            using (Native.Utf8String b = new Native.Utf8String(lobbyId)) Check(Native.LM_RequestLobbyJoin(a.Pointer, b.Pointer), "Lobby join request failed");
        }
        public void ApproveLobbyJoin(string peerId) { using (Native.Utf8String a = new Native.Utf8String(peerId)) Check(Native.LM_ApproveLobbyJoin(a.Pointer), "Lobby join approval failed"); }
        public void LeaveLobby() { Native.LM_LeaveLobby(); }
        public void Listen(string address)
        {
            using (Native.Utf8String a = new Native.Utf8String(address))
            {
                int result = Native.LM_Listen(a.Pointer);
                if (result != 0) throw new InvalidOperationException("Network listen failed: " + result);
            }
        }
        public void Connect(string address, string expectedUserId)
        {
            using (Native.Utf8String a = new Native.Utf8String(address))
            using (Native.Utf8String b = new Native.Utf8String(expectedUserId))
            {
                int result = Native.LM_Connect(a.Pointer, b.Pointer);
                if (result != 0) throw new InvalidOperationException("Peer connection failed: " + result);
            }
        }
        public int PeerCount { get { return Native.LM_GetPeerCount(); } }
        public void Send(string peerId, string messageType, string payloadJson)
        {
            using (Native.Utf8String a = new Native.Utf8String(peerId))
            using (Native.Utf8String b = new Native.Utf8String(messageType))
            using (Native.Utf8String c = new Native.Utf8String(payloadJson)) Check(Native.LM_SendMessage(a.Pointer, b.Pointer, c.Pointer), "Network send failed");
        }
        public void SendGameDatagram(string peerId, byte[] payload)
        {
            if (payload == null || payload.Length == 0 || payload.Length > 1100) throw new ArgumentOutOfRangeException("payload");
            using (Native.Utf8String a = new Native.Utf8String(peerId)) Check(Native.LM_SendGameDatagram(a.Pointer, payload, payload.Length), "Game datagram send failed");
        }
        private static void Check(int result, string message) { if (result != 0) throw new InvalidOperationException(message + ": " + result); }
        public void Dispose() { if (started) { Native.LM_Stop(); started = false; } }
    }
}
