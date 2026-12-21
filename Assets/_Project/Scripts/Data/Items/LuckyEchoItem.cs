using UnityEngine;

namespace DiceSiege.Data.Items
{
    /// <summary>
    /// Lucky Echo (11): sonucun bir kısmı aynı yerde kısa gecikmeyle ikinci kez çalışır (Echo buff'ının kalıcı
    /// küçük hali). Zar o atışta Echo buff'ı aldıysa ek zar atılmaz (üçüncü tetikleme yok).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Items/Lucky Echo", fileName = "Item_LuckyEcho")]
    public class LuckyEchoItem : DieItemConfig
    {
        [Header("Lucky Echo")]
        [Range(0f, 1f)] public float chance = 0.2f;
        [Tooltip("İkinci tetiklemenin gecikmesi (sn, oyun zamanı).")]
        public float delay = 0.35f;

        public override float EchoChance => chance;
        public override float EchoDelay => delay;

        public override string Describe() => Text("{0}% chance:\nresult triggers twice", Num(chance * 100f));
    }
}
