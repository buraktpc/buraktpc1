namespace KelimeZirvesi.Core
{
    public static class CommerceRewards
    {
        public static readonly int[] Packs = { 25, 75, 200 };
        public static bool Deliver(SaveStore store, Wallet wallet, string id, string receipt, int count, out bool added)
        {
            added = false;
            if (string.IsNullOrWhiteSpace(receipt) || count < 1 || count > 999) return false;
            bool ad = id == "video";
            int units = ad && count == 1 ? 50 : 0;
            foreach (int n in Packs) if (id == "kz_gems_" + n) units = n;
            if (units == 0) return false;
            string key = (ad ? "video:" : "play:") + receipt;
            var currency = ad ? Currency.coins : Currency.diamonds;
            if (!wallet.Granted(key))
            {
                if (wallet.Get(currency) > int.MaxValue - units * count) return false;
                added = wallet.Add(currency, units * count, id, key);
                if (!added) return false;
            }
            // Persist both balance and receipt before telling Play to consume a purchase.
            store.Flush();
            return true;
        }
    }
}
