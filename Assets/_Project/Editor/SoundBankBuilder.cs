using System;
using System.Collections.Generic;
using System.IO;
using DiceSiege.Core;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 31: SoundBank'i ses hattının manifestlerinden kurar (<c>Tools/AudioPipeline</c> yazar):
    /// <c>Assets/_Project/Audio/SFX/manifest.tsv</c> (efektler) ve <c>Assets/_Project/Audio/Jingles/manifest.tsv</c> (jingle'lar).
    /// Satır: kimlik, düzey, perde aralığı, eş zamanlı sınır, en eskiyi kes, bekleme, öncelik, kanal, klipler (manifestin klasörüne
    /// göre), not. Manifest kaynaktır: bankada elle yapılan düzey değişikliği yeniden kurulunca gider (miks manifestte yapılır).
    /// Menü: DiceSiege/Audio/Rebuild Sound Bank.
    /// </summary>
    public static class SoundBankBuilder
    {
        public const string BankPath = "Assets/_Project/Audio/SoundBank.asset";
        private static readonly string[] Manifests =
        {
            "Assets/_Project/Audio/SFX/manifest.tsv",
            "Assets/_Project/Audio/Jingles/manifest.tsv"
        };

        [MenuItem("DiceSiege/Audio/Rebuild Sound Bank")]
        public static void RebuildMenu() => Debug.Log(Build());

        /// <summary>Bankayı kurar; özet döner (kimlik, klip, eksik).</summary>
        public static string Build()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            var defs = new List<SoundDef>();
            var seen = new HashSet<SfxId>();
            int clips = 0;
            var problems = new List<string>();
            foreach (var manifest in Manifests)
            {
                if (!File.Exists(manifest)) continue;
                string dir = manifest.Substring(0, manifest.LastIndexOf('/') + 1);
                foreach (var raw in File.ReadAllLines(manifest))
                {
                    if (raw.Length == 0 || raw[0] == '#') continue;
                    var f = raw.Split('\t');
                    if (f.Length < 10) { problems.Add("short line: " + raw); continue; }
                    if (!Enum.TryParse(f[0], out SfxId id)) { problems.Add("unknown id " + f[0]); continue; }
                    if (!seen.Add(id)) { problems.Add("duplicate " + id); continue; }
                    var list = new List<AudioClip>();
                    foreach (var rel in f[9].Split(','))
                    {
                        if (rel.Length == 0) continue;
                        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(dir + rel);
                        if (clip == null) problems.Add("missing clip " + dir + rel);
                        else list.Add(clip);
                    }
                    clips += list.Count;
                    defs.Add(new SoundDef
                    {
                        id = id,
                        clips = list.ToArray(),
                        volume = F(f[1]),
                        pitch = new Vector2(F(f[2]), F(f[3])),
                        maxVoices = int.Parse(f[4]),
                        stealOldest = f[5] == "1",
                        cooldown = F(f[6]),
                        priority = int.Parse(f[7]),
                        group = (SoundGroup)Enum.Parse(typeof(SoundGroup), f[8]),
                        note = f.Length > 10 ? f[10] : ""
                    });
                }
            }
            defs.Sort((a, b) => ((int)a.id).CompareTo((int)b.id));
            bank.sounds = defs.ToArray();
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            string missing = "";
            foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
                if (id != SfxId.None && !seen.Contains(id)) missing += id + " ";
            return "[SOUNDBANK] " + defs.Count + " sounds, " + clips + " clips" + (problems.Count > 0 ? " | problems: " + string.Join("; ", problems) : "")
                   + (missing.Length > 0 ? " | no sound yet: " + missing : "");
        }

        private static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }
}
