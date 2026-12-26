#if UNITY_IOS
// Stands in for AndroidJavaObject on iPhone, with the same Call shapes, so CommercePanel and
// CloudPanel run the same code on both phones. The other side is Plugins/iOS/KZBridge.swift.
using System;
using System.Runtime.InteropServices;

namespace KelimeZirvesi.Game
{
    public sealed class AppleBridge : IDisposable
    {
        [DllImport("__Internal")] static extern void kz_call(string service, string method, string a, string b);
        [DllImport("__Internal")] static extern string kz_poll(string service);

        readonly string service;

        public AppleBridge(string service) { this.service = service; Call("open"); }

        public void Call(string method, params object[] args) =>
            kz_call(service, method, Text(args, 0), Text(args, 1));

        /// Only "poll" returns something.
        public T Call<T>(string method) where T : class
        {
            if (method != "poll") throw new ArgumentException(method);
            return kz_poll(service) as T;
        }

        static string Text(object[] args, int i) =>
            i >= args.Length ? "" : args[i] is bool on ? (on ? "1" : "0")
            : Convert.ToString(args[i], System.Globalization.CultureInfo.InvariantCulture) ?? "";

        public void Dispose() { }
    }
}
#endif
