using System;
using UnityEngine;
using FPSFramework.Combat;

namespace FPSFramework.Player
{
    /// <summary>
    /// Mengelola kesehatan pemain (Player Health):
    /// - Mengimplementasikan IDamageable agar pemain dapat menerima damage dari tembakan bot musuh.
    /// - Menyediakan event untuk sinkronisasi HP dan efek flash merah di FPSTacticalHUD.
    /// - Mengatur status kematian dan respawn otomatis.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [Header("Pengaturan Health")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private bool autoRespawn = true;
        [SerializeField] private float respawnDelay = 3.5f;

        [Header("Pengaturan Mitigasi Armor (CS2 Standard)")]
        [SerializeField] private float bodyArmorAbsorptionRatio = 0.65f; // 65% diserap armor, 35% tembus ke HP
        [SerializeField] private float helmetAbsorptionRatio = 0.70f;    // 70% diserap helm/armor, 30% tembus ke HP

        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public float CurrentArmor { get; private set; } = 0f;
        public float MaxArmor => 100f;
        public bool HasHelmet { get; private set; } = false;
        public bool IsDead { get; private set; }
        public bool AutoRespawn
        {
            get => autoRespawn;
            set => autoRespawn = value;
        }

        public static event Action OnAnyPlayerDied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnAnyPlayerDied = null;
        }

        public event Action<float, float> OnHealthChanged; // current, max
        public event Action<float, float> OnArmorChanged;  // current, max
        public event Action<Vector3> OnDamaged;           // hitDirection
        public event Action OnDied;
        public event Action OnRespawned;

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        private void Awake()
        {
            CurrentHealth = maxHealth;
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
        }

        public void SetArmor(float armor, bool helmet)
        {
            CurrentArmor = Mathf.Clamp(armor, 0f, MaxArmor);
            HasHelmet = helmet;
            OnArmorChanged?.Invoke(CurrentArmor, MaxArmor);
        }

        public void EquipHelmet()
        {
            HasHelmet = true;
            OnArmorChanged?.Invoke(CurrentArmor, MaxArmor);
        }

        public void RepairArmor(float amount)
        {
            if (IsDead || amount <= 0f) return;
            CurrentArmor = Mathf.Clamp(CurrentArmor + amount, 0f, MaxArmor);
            OnArmorChanged?.Invoke(CurrentArmor, MaxArmor);
        }

        public void TakeDamage(float damage, HitboxType hitbox, Vector3 hitPoint, Vector3 hitDirection)
        {
            if (IsDead || damage <= 0f) return;

            float damageToHealth = damage;
            bool armorHit = false;

            if (hitbox == HitboxType.Head)
            {
                if (HasHelmet && CurrentArmor > 0f)
                {
                    // Helm menyerap 70% damage ke armor dan hanya 30% tembus ke HP
                    float armorAbsorb = damage * helmetAbsorptionRatio;
                    float absorbed = Mathf.Min(CurrentArmor, armorAbsorb);
                    CurrentArmor -= absorbed;
                    if (CurrentArmor <= 0f)
                    {
                        CurrentArmor = 0f;
                        HasHelmet = false;
                    }
                    damageToHealth = (damage - absorbed);
                    armorHit = true;
                }
                else
                {
                    // Tanpa helm: full 100% damage kritis ke HP
                    damageToHealth = damage;
                }
            }
            else
            {
                if (CurrentArmor > 0f)
                {
                    // Kevlar menyerap 65% damage ke armor dan hanya 35% tembus ke HP
                    float armorAbsorb = damage * bodyArmorAbsorptionRatio;
                    float absorbed = Mathf.Min(CurrentArmor, armorAbsorb);
                    CurrentArmor -= absorbed;
                    if (CurrentArmor <= 0f)
                    {
                        CurrentArmor = 0f;
                        HasHelmet = false;
                    }
                    damageToHealth = (damage - absorbed);
                    armorHit = true;
                }
            }

            if (armorHit)
            {
                OnArmorChanged?.Invoke(CurrentArmor, MaxArmor);
            }

            CurrentHealth = Mathf.Max(0f, CurrentHealth - damageToHealth);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnDamaged?.Invoke(hitDirection);

            if (CurrentHealth <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
            IsDead = true;
            GameStateCoordinator.ExistingInstance?.SetPlayerDead(true);
            OnDied?.Invoke();
            OnAnyPlayerDied?.Invoke();

            if (autoRespawn)
            {
                Invoke(nameof(Respawn), respawnDelay);
            }
        }

        private void OnDisable()
        {
            CancelInvoke(nameof(Respawn));
        }

        public void Respawn()
        {
            CancelInvoke(nameof(Respawn));
            CurrentHealth = maxHealth;
            IsDead = false;

            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            transform.position = _spawnPosition;
            transform.rotation = _spawnRotation;
            if (cc != null) cc.enabled = true;

            GameStateCoordinator.ExistingInstance?.SetPlayerDead(false);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnRespawned?.Invoke();
        }

        public void ResetHealthForNewRound(Vector3 spawnPos, Quaternion spawnRot)
        {
            CancelInvoke(nameof(Respawn));
            CurrentHealth = maxHealth;
            IsDead = false;
            _spawnPosition = spawnPos;
            _spawnRotation = spawnRot;

            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            transform.position = spawnPos;
            transform.rotation = spawnRot;
            if (cc != null) cc.enabled = true;

            GameStateCoordinator.ExistingInstance?.SetPlayerDead(false);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnRespawned?.Invoke();
        }

        public void ResetArmorForNewRound(bool keepArmor)
        {
            if (!keepArmor)
            {
                CurrentArmor = 0f;
                HasHelmet = false;
            }
            OnArmorChanged?.Invoke(CurrentArmor, MaxArmor);
        }

        public void SetSpawnPoint(Vector3 pos, Quaternion rot)
        {
            _spawnPosition = pos;
            _spawnRotation = rot;
        }
    }
}
