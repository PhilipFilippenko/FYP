using System;
using UnityEngine;

namespace FYP
{
    public class Health : MonoBehaviour
    {
        [NonSerialized] public float maxHealth = 100f;
        [NonSerialized] public float currentHealth;
        [NonSerialized] public bool invulnerable;

        public Action<float> onDamaged;
        public Action onDied;

        void Awake()
        {
            currentHealth = maxHealth;
        }

        public bool IsDead()
        {
            return currentHealth <= 0;
        }

        public bool TakeDamage(float amount)
        {
            if (IsDead() || invulnerable)
                return false;

            currentHealth -= amount;
            if (currentHealth < 0)
                currentHealth = 0;

            if (onDamaged != null)
                onDamaged(amount);

            if (IsDead() && onDied != null)
                onDied();
            return true;
        }

        public void ResetHealth()
        {
            currentHealth = maxHealth;
            invulnerable = false;
        }
    }
}
