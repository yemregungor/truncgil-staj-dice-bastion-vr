using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// 32 (hata turu): Android geri tuşu (editörde Escape). Açık pencereler geri tuşunu öncelik sırasıyla kendileri işler:
    /// Ayarlar (33, SettingsScreen), Daily penceresi (DailyScreen), koşu özetinin üstündeki Market (UpgradesScreen),
    /// çıkış onayı / ana ekran sekmeleri (ArenaListScreen). İşleyen çıkmazsa RunController'ın koşu davranışı (duraklat / devam,
    /// özetten ana ekran).
    /// </summary>
    public static class BackKey
    {
        /// <summary>Öncelikler (büyük önce).</summary>
        public const int SettingsPriority = 95, DailyPriority = 90, MarketPriority = 80, HomePriority = 10;

        private struct Entry
        {
            public int Priority;
            public Func<bool> Handler;
        }

        private static readonly List<Entry> Entries = new List<Entry>();

        // alan yeniden yüklenmeden Play'e girilirse eski kayıtlar kalmasın
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Entries.Clear();

        /// <summary>İşleyici ekler; true dönerse geri tuşu tüketilmiş olur.</summary>
        public static void Register(int priority, Func<bool> handler)
        {
            if (handler == null) return;
            Unregister(handler);
            int i = 0;
            while (i < Entries.Count && Entries[i].Priority >= priority) i++;
            Entries.Insert(i, new Entry { Priority = priority, Handler = handler });
        }

        public static void Unregister(Func<bool> handler)
        {
            for (int i = Entries.Count - 1; i >= 0; i--)
                if (Entries[i].Handler == handler) Entries.RemoveAt(i);
        }

        /// <summary>Geri tuşunu işleyicilere sırayla verir. Biri işlediyse true.</summary>
        public static bool Handle()
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                var h = Entries[i].Handler;
                if (h != null && h()) return true;
            }
            return false;
        }
    }
}
