#if UNITY_EDITOR   // 37: debug katmanı yalnız editörde (yayında yok; sahnedeki nesnesi EditorOnly)
using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.Dice
{
    /// <summary>
    /// Adim 2 - saf fizik denemesi.
    /// Firlatma yok: zar yukaridan birakilir, karakterini izleriz.
    /// SPACE veya sol tik: zar birak.  C: temizle.
    /// </summary>
    public class DiceDropTester : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField] private GameObject diePrefab;
        [SerializeField] private Transform diceParent;

        [Header("Birakma")]
        [SerializeField] private Vector3 dropPoint = new Vector3(0f, 6f, 10.5f);
        [SerializeField] private float dropSpread = 1.5f;
        [SerializeField] private float initialSpin = 12f;
        [SerializeField] private int maxDice = 12;

        [Header("Durma esigi")]
        [SerializeField] private float linearStopThreshold = 0.06f;
        [SerializeField] private float angularStopThreshold = 0.35f;
        [SerializeField] private int stableFramesNeeded = 4;
        [SerializeField] private float hardTimeout = 3f;

        private readonly List<DieTrack> _dice = new List<DieTrack>();

        private class DieTrack
        {
            public GameObject Go;
            public Rigidbody Rb;
            public float SpawnTime;
            public float SettleTime = -1f;
            public float AccumulatedRadians;
            public int StableFrames;
            public bool Reported;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)) Drop();
            if (Input.GetKeyDown(KeyCode.C)) ClearAll();
        }

        private void FixedUpdate()
        {
            for (int i = 0; i < _dice.Count; i++)
            {
                var d = _dice[i];
                if (d.Go == null || d.Reported) continue;

                d.AccumulatedRadians += d.Rb.angularVelocity.magnitude * Time.fixedDeltaTime;

                bool slow = d.Rb.linearVelocity.magnitude < linearStopThreshold
                            && d.Rb.angularVelocity.magnitude < angularStopThreshold;
                d.StableFrames = slow ? d.StableFrames + 1 : 0;

                float age = Time.time - d.SpawnTime;
                if (d.StableFrames >= stableFramesNeeded || age >= hardTimeout)
                {
                    d.SettleTime = age;
                    d.Reported = true;
                    float turns = d.AccumulatedRadians / (2f * Mathf.PI);
                    Debug.Log(string.Format(
                        "[DIE] durma {0:F2} sn | toplam donus {1:F1} tur | zorla={2}",
                        d.SettleTime, turns, d.StableFrames < stableFramesNeeded));
                }
            }
        }

        public GameObject Drop()
        {
            if (diePrefab == null) { Debug.LogWarning("[DIE] diePrefab is not assigned"); return null; }

            while (_dice.Count >= maxDice)
            {
                if (_dice[0].Go != null) Destroy(_dice[0].Go);
                _dice.RemoveAt(0);
            }

            var pos = dropPoint + new Vector3(
                Random.Range(-dropSpread, dropSpread), 0f, Random.Range(-dropSpread, dropSpread));

            var go = Instantiate(diePrefab, pos, Random.rotation, diceParent);
            var rb = go.GetComponent<Rigidbody>();
            rb.maxAngularVelocity = 50f;
            rb.angularVelocity = Random.onUnitSphere * initialSpin;

            _dice.Add(new DieTrack { Go = go, Rb = rb, SpawnTime = Time.time });
            return go;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _dice.Count; i++)
                if (_dice[i].Go != null) Destroy(_dice[i].Go);
            _dice.Clear();
        }
    }
}
#endif
