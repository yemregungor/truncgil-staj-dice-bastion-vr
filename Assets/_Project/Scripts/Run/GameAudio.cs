using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Bosses;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Run
{
    /// <summary>
    /// Akışın sesleri (31): oyunun olaylarını dinler, sesi ve titreşimi çalar; oynanışın kendisine dokunmaz.
    /// Koşu: seviye kartı, zafer / yenilgi jingle'ı, Devam Et. Dalga: son 3 sn geri sayım tıkı, dalga başı (büyük dalga /
    /// final alarmı), dalga temizlendi. Core: kalkanın emmesi, birikerek %10 can kaybında vuruş + uyarı titreşimi, %25'in
    /// altında kalp atışı, yıkılış. Boss: geliş, eşik, hareketler, ölüm. Düşman: elit gelişi, kalkan verme / kırılma, büyük ölüm.
    /// Draft: açılış, onay (birleştirme / yükseltmede çan + titreşim). Dükkân: açılış.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private Castle castle;
        [SerializeField] private DraftController draft;
        [SerializeField] private ShopController shop;
        [SerializeField] private BossSystem bosses;
        [SerializeField] private EnemyManager enemies;
        [Tooltip("Geri sayımın son kaç saniyesi tıklar.")]
        [SerializeField, Min(0)] private int countTicks = 3;
        [Tooltip("Core bu oran kadar (birikerek) can kaybedince vuruş sesi + uyarı titreşimi.")]
        [SerializeField, Range(0.01f, 1f)] private float coreHitStep = 0.1f;
        [Tooltip("Core canı bu oranın altındayken kalp atışı.")]
        [SerializeField, Range(0f, 1f)] private float coreLowFraction = 0.25f;
        [Tooltip("Kalp atışı aralığı (sn, oyun zamanı).")]
        [SerializeField, Min(0.3f)] private float heartbeatInterval = 1.1f;
        [Tooltip("Bu yarıçaptan büyük düşmanın ölümüne derin patlama (EnemyDeathBig).")]
        [SerializeField, Min(0f)] private float bigEnemyRadius = 0.6f;

        private int _lastTick = -1;
        private float _hitAccum;
        private float _nextBeat;

        /// <summary>Test sayaçları.</summary>
        public int Ticks, CoreHits, Heartbeats, WaveStarts, WaveClears, BossSounds;

        private void OnEnable()
        {
            if (run != null)
            {
                run.LevelStarted += OnLevelStarted;
                run.StateChanged += OnStateChanged;
                run.Continued += OnContinued;
            }
            if (waves != null)
            {
                waves.WaveStarted += OnWaveStarted;
                waves.WaveCleared += OnWaveCleared;
            }
            if (castle != null)
            {
                castle.Damaged += OnCoreDamaged;
                castle.Absorbed += OnAbsorbed;
                castle.Destroyed += OnCoreDestroyed;
            }
            if (draft != null)
            {
                draft.Opened += OnDraftOpened;
                draft.Applied += OnDraftApplied;
            }
            if (shop != null) shop.Opened += OnShopOpened;
            if (bosses != null)
            {
                bosses.PhaseStarted += OnBossPhase;
                bosses.ActionExecuted += OnBossAction;
            }
            if (enemies != null)
            {
                enemies.Spawned += OnSpawned;
                enemies.Killed += OnKilled;
                enemies.ShieldBroken += OnShieldBroken;
                enemies.ShieldGiven += OnShieldGiven;
                enemies.BossStruck += OnBossStruck;
            }
        }

        private void OnDisable()
        {
            if (run != null)
            {
                run.LevelStarted -= OnLevelStarted;
                run.StateChanged -= OnStateChanged;
                run.Continued -= OnContinued;
            }
            if (waves != null)
            {
                waves.WaveStarted -= OnWaveStarted;
                waves.WaveCleared -= OnWaveCleared;
            }
            if (castle != null)
            {
                castle.Damaged -= OnCoreDamaged;
                castle.Absorbed -= OnAbsorbed;
                castle.Destroyed -= OnCoreDestroyed;
            }
            if (draft != null)
            {
                draft.Opened -= OnDraftOpened;
                draft.Applied -= OnDraftApplied;
            }
            if (shop != null) shop.Opened -= OnShopOpened;
            if (bosses != null)
            {
                bosses.PhaseStarted -= OnBossPhase;
                bosses.ActionExecuted -= OnBossAction;
            }
            if (enemies != null)
            {
                enemies.Spawned -= OnSpawned;
                enemies.Killed -= OnKilled;
                enemies.ShieldBroken -= OnShieldBroken;
                enemies.ShieldGiven -= OnShieldGiven;
                enemies.BossStruck -= OnBossStruck;
            }
        }

        private bool Live => run != null && run.State == RunState.Playing && !run.IsPaused && !run.ContinuePending;

        private void Update()
        {
            // geri sayım: son countTicks saniyenin her birinde bir tık (sonuncusu tiz)
            int tick = -1;
            if (Live && waves != null && waves.Phase == WavePhase.Countdown && waves.Running && (draft == null || !draft.IsOpen))
            {
                int sec = Mathf.CeilToInt(waves.Countdown);
                if (sec >= 1 && sec <= countTicks) tick = sec;
            }
            if (tick != _lastTick)
            {
                _lastTick = tick;
                if (tick > 0)
                {
                    Ticks++;
                    Sfx.Emit(SfxId.CountTick, tick == 1 ? 1.25f : 1f);
                }
            }

            // kalp atışı: Core canı düşükken
            if (Live && castle != null && !castle.IsDestroyed && castle.Hp < castle.MaxHp * coreLowFraction)
            {
                if (Time.time >= _nextBeat)
                {
                    _nextBeat = Time.time + heartbeatInterval;
                    Heartbeats++;
                    Sfx.Emit(SfxId.CoreLow);
                }
            }
            else _nextBeat = Mathf.Min(_nextBeat, Time.time + 0.4f);
        }

        // ------------------------------------------------------------------ koşu

        private void OnLevelStarted(LevelRef level, int tier)
        {
            _hitAccum = 0f;
            _lastTick = -1;
            Sfx.Emit(SfxId.IntroCard);
        }

        private void OnStateChanged(RunState s)
        {
            if (s == RunState.Victory)
            {
                Sfx.Emit(SfxId.Victory);
                Haptics.Play(HapticKind.Success);
            }
            else if (s == RunState.Defeated)
            {
                Sfx.Emit(SfxId.Defeat);
            }
        }

        private void OnContinued()
        {
            _hitAccum = 0f;
            Sfx.Emit(SfxId.ContinueRevive);
            Haptics.Play(HapticKind.Success);
        }

        // ------------------------------------------------------------------ dalga

        private void OnWaveStarted(int wave)
        {
            WaveStarts++;
            switch (waves.CurrentKind)
            {
                case WaveKind.Huge:
                    Sfx.Emit(SfxId.BigWave);
                    Haptics.Play(HapticKind.Medium);
                    break;
                case WaveKind.Final:
                    Sfx.Emit(SfxId.FinalAssault);
                    Haptics.Play(HapticKind.Medium);
                    break;
                default:
                    Sfx.Emit(SfxId.WaveStart);   // boss dalgasında boss'un gelişi ayrıca (BossArrive)
                    break;
            }
        }

        private void OnWaveCleared(int wave)
        {
            if (waves.IsFinal) return;   // son dalga: zafer jingle'ı
            WaveClears++;
            Sfx.Emit(SfxId.WaveClear);
        }

        // ------------------------------------------------------------------ Core

        private void OnCoreDamaged(Castle c, float amount)
        {
            _hitAccum += amount;
            if (_hitAccum < c.MaxHp * coreHitStep || c.IsDestroyed) return;
            _hitAccum = 0f;
            CoreHits++;
            Sfx.Emit(SfxId.CoreHit);
            Haptics.Play(HapticKind.Warning);
        }

        private void OnAbsorbed(Castle c, float amount) => Sfx.Emit(SfxId.ShieldAbsorb);

        private void OnCoreDestroyed(Castle c)
        {
            Sfx.Emit(SfxId.CoreDown);
            Haptics.Play(HapticKind.Heavy);
        }

        // ------------------------------------------------------------------ draft / dükkân

        private void OnDraftOpened(DraftController d) => Sfx.Emit(SfxId.DraftOpen);

        private void OnDraftApplied(DraftController d, DraftPlacement p)
        {
            if (p.Kind == PlaceKind.Merge || p.Kind == PlaceKind.Upgrade)
            {
                Sfx.Emit(SfxId.CardMerge, p.After.level >= 3 ? 1.12f : 1f);
                Haptics.Play(HapticKind.Success);
            }
            else Sfx.Emit(SfxId.Confirm);
        }

        private void OnShopOpened(ShopController s) => Sfx.Emit(SfxId.ShopOpen);

        // ------------------------------------------------------------------ boss

        private static bool IsBoss(Enemy e) => e != null && e.Config != null && (e.Config.boss != null || e.Config.isBoss);

        private void OnBossPhase(Enemy e, int phase)
        {
            BossSounds++;
            Sfx.EmitAt(SfxId.BossPhase, e.Position);
            Haptics.Play(HapticKind.Heavy);
        }

        private void OnBossAction(Enemy e, BossAction act, int phase)
        {
            SfxId id = SfxId.None;
            float pitch = 1f;
            if (act is ShedAction) id = SfxId.BossShed;
            else if (act is FreezeDieAction) id = SfxId.BossFreeze;
            else if (act is IcePatchAction) { id = SfxId.BossFreeze; pitch = 0.85f; }
            else if (act is SwallowDieAction) id = SfxId.BossSwallow;
            else if (act is ShellAction) id = SfxId.BossShell;
            else if (act is StealDieAction) id = SfxId.BossSteal;
            else if (act is VentStompAction) { id = SfxId.VentEruption; pitch = 0.8f; }
            else if (act is SummonAction) { id = SfxId.EliteWarp; pitch = 1.15f; }
            if (id == SfxId.None) return;
            BossSounds++;
            Sfx.EmitAt(id, e != null ? e.Position : Vector3.zero, pitch);
        }

        private void OnBossStruck(Enemy e, int strikes) => Haptics.Play(HapticKind.Heavy);   // ses: Core vuruşu (OnCoreDamaged)

        // ------------------------------------------------------------------ düşmanlar

        private void OnSpawned(Enemy e)
        {
            var cfg = e.Config;
            if (cfg == null) return;
            if (IsBoss(e))
            {
                BossSounds++;
                Sfx.EmitAt(SfxId.BossArrive, e.Position);
                Haptics.Play(HapticKind.Heavy);
            }
            else if (!string.IsNullOrEmpty(cfg.id) && cfg.id.StartsWith("elite")) Sfx.EmitAt(SfxId.EliteWarp, e.Position);
        }

        private void OnKilled(Enemy e)
        {
            if (IsBoss(e))
            {
                BossSounds++;
                Sfx.EmitAt(SfxId.BossDeath, e.Position);
                Haptics.Play(HapticKind.Heavy);
            }
            else if (e.Config != null && e.Config.radius >= bigEnemyRadius) Sfx.EmitAt(SfxId.EnemyDeathBig, e.Position);
        }

        private void OnShieldBroken(Enemy e) => Sfx.EmitAt(IsBoss(e) ? SfxId.BossShellBreak : SfxId.CrystalShieldBreak, e.Position);

        private void OnShieldGiven(Enemy warden, Enemy target) => Sfx.EmitAt(SfxId.WardenShield, target.Position);
    }
}
