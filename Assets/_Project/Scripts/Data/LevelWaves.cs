using System;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// Dalganın türü (12): bölümün son dalgası büyük, seviyenin son dalgası final.
    /// 24: boss seviyesinin son dalgası Boss (boss + eskort). Sıra değişmez (kayıtlı varlıklarda sayı olarak duruyor).
    /// </summary>
    public enum WaveKind
    {
        Normal,
        /// <summary>Bölüm sonu: kalabalık dalga + elit; ardından büyük draft (Design Session #10).</summary>
        Huge,
        /// <summary>Seviyenin son dalgası: temizlenince zafer, draft yok.</summary>
        Final,
        /// <summary>24: boss seviyesinin son dalgası (boss + eskort); boss ölünce ve dalga temizlenince zafer.</summary>
        Boss
    }

    [Serializable]
    public struct WaveEnemyEntry
    {
        public EnemyConfig enemy;
        [Min(0f)] public float weight;
    }

    /// <summary>Bir dalganın tarifi (12, Design Session #10: karma): bütçe + kadro + tür + elit. Spawner bütçeyi rastgele harcar.</summary>
    [Serializable]
    public class WaveRecipe
    {
        public WaveKind kind = WaveKind.Normal;
        [Tooltip("Bütçe (maliyet: Infantry 5, Raider 7, Flying Courier 12, Tank 30). 24: seviyenin zorluk değeriyle çarpılır.")]
        [Min(0f)] public float budget = 30f;
        [Tooltip("Boşsa bölümün kadrosu kullanılır.")]
        public WaveEnemyEntry[] enemies;
        [Tooltip("Dalganın son grubuyla çıkan elit düşmanlar (bütçeden bağımsız, aynı anda en fazla sınırına takılmaz). " +
                 "24: Boss dalgasında boss da burada.")]
        public EnemyConfig[] elites;
        [Tooltip("Grup büyüklüğü çarpanı; gruplar arası süre bununla bölünür (büyük dalga: 1.5).")]
        [Min(0.1f)] public float groupScale = 1f;
        [Tooltip("27 düzeltme turu: dalganın yürüme hızı çarpanı (seviye içi hız rampası: ilk bölüm yavaş, zarlar boşken). " +
                 "Seviyenin ve gezegenin hızıyla çarpılır. 0: 1.")]
        [Min(0f)] public float speedScale;
    }

    /// <summary>Bir bölüm (12; 24'te 12'deki ArenaSection'ın yeni adı): kadro + dalga tarifleri.</summary>
    [Serializable]
    public class LevelSection
    {
        [Tooltip("Bölümün varsayılan kadrosu (dalga tarifi kendi kadrosunu verebilir).")]
        public WaveEnemyEntry[] roster;
        public WaveRecipe[] waves;
    }
}
