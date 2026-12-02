using System;
using System.Collections;
using UnityEngine;

namespace FYP
{
    public enum BossState
    {
        Idle,
        Walking,
        Windup,
        Active,
        Recovery,
        Dormant,
        Intro,
        Staggered,
        Strafing,
        BackingOff
    }

    public class BossController : MonoBehaviour
    {
        public BossProfile profile;
        public BossBrain brain;
        public FYPPlayerController player;
        public AttemptManager attempts;
        public readonly Vector3 arenaCenter;
        float arenaRadius = 27f;
        const float idleMin = 0.25f;
        const float idleMax = 1.4f;
        public string[] delayable = { "Slam", "Sweep", "Uppercut", "Thrust", "Stomp" };
        const float delayChance = 0.2f;
        const float delayMin = 0.35f;
        const float delayMax = 0.6f;
        const float comboStopChance = 0.35f;
        const int rhythmSeed = 777;
        [NonSerialized] public float currentDelay;

        [NonSerialized] public BossState state;
        [NonSerialized] public int currentAttack = -1;
        [NonSerialized] public float poise;
        [NonSerialized] public int strafeDirection = 1;
        [NonSerialized] public bool criticalTaken;

        public System.Action<int> onAttackStarted;
        public System.Action<string, string, float> onAttackResolved;
        public System.Action<Vector3, Vector3, float> onRockThrown;
        public System.Action onStaggered;
        public System.Action onIntroStarted;

        Health health;
        float idleTimer;
        float lastPoiseHit;
        bool introDone;
        bool roared;
        System.Random rhythm;

        bool CanDelay(string attackName)
        {
            foreach (string name in delayable)
            {
                if (name == attackName)
                    return true;
            }
            return false;
        }

        float NextIdle()
        {
            return idleMin + (idleMax - idleMin) * (float)rhythm.NextDouble();
        }

        void Awake()
        {
            health = GetComponent<Health>();
            health.maxHealth = 500f;
            health.ResetHealth();
            rhythm = new System.Random(rhythmSeed);
            attempts.onAttemptStarted += OnAttemptStarted;
            health.onDamaged += OnDamaged;
        }

        void OnAttemptStarted(int attempt)
        {
            StopAllCoroutines();
            state = introDone ? BossState.Idle : BossState.Dormant;
            currentAttack = -1;
            idleTimer = NextIdle();
            poise = profile.poise;
            roared = false;
            brain.ResetForAttempt();
        }

        void LateUpdate()
        {
            Vector3 offset = Flat(transform.position - arenaCenter);
            if (offset.magnitude > arenaRadius)
            {
                Vector3 inside = arenaCenter + offset.normalized * arenaRadius;
                transform.position = new Vector3(inside.x, transform.position.y, inside.z);
            }
        }

        void Update()
        {
            if (!attempts.attemptActive || health.IsDead() || player.health.IsDead())
                return;

            if (Time.time - lastPoiseHit > profile.poiseRegenDelay)
                poise = profile.poise;

            if (state == BossState.Windup || state == BossState.Active || state == BossState.Recovery
                || state == BossState.Intro || state == BossState.Staggered)
                return;

            float distance = GetDistanceToPlayer();
            if (state == BossState.Dormant)
            {
                if (distance <= profile.wakeDistance)
                    StartCoroutine(IntroRoutine());
                return;
            }

            if (!roared && profile.roarAttack >= 0 && health.currentHealth <= health.maxHealth * profile.roarAtHealth)
            {
                roared = true;
                StartCoroutine(AttackRoutine(profile.roarAttack));
                return;
            }

            TurnTowardPlayer(profile.turnSpeed, 0);
            Vector3 toPlayer = Flat(player.transform.position - transform.position);
            float angle = Vector3.SignedAngle(transform.forward, toPlayer, Vector3.up);

            if (idleTimer > 0)
            {
                idleTimer -= Time.deltaTime;
                if (distance > profile.preferredDistance)
                    WalkTowardPlayer();
                else if (distance < profile.backOffDistance)
                    StepBack();
                else if (Mathf.Abs(angle) > 45)
                    state = BossState.Idle;
                else
                    Strafe();
                return;
            }

            int choice = brain.ChooseAttack(distance, angle);
            if (choice < 0)
            {
                WalkTowardPlayer();
                return;
            }

            StartCoroutine(AttackRoutine(choice));
        }

        void OnDamaged(float amount)
        {
            if (state == BossState.Dormant && attempts.attemptActive && !health.IsDead())
                StartCoroutine(IntroRoutine());
        }

        IEnumerator IntroRoutine()
        {
            state = BossState.Intro;
            introDone = true;
            if (onIntroStarted != null)
                onIntroStarted();
            yield return new WaitForSeconds(profile.introTime);
            state = BossState.Idle;
            idleTimer = NextIdle();
        }

        public void TakePoiseDamage(float amount)
        {
            if (health.IsDead() || state == BossState.Dormant || state == BossState.Intro || state == BossState.Staggered)
                return;
            lastPoiseHit = Time.time;
            poise -= amount;
            if (poise > 0)
                return;

            StopAllCoroutines();
            if (currentAttack >= 0 && onAttackResolved != null)
                onAttackResolved(profile.attacks[currentAttack].name, "Interrupted", 0);
            StartCoroutine(StaggerRoutine());
        }

        IEnumerator StaggerRoutine()
        {
            state = BossState.Staggered;
            currentAttack = -1;
            criticalTaken = false;
            if (onStaggered != null)
                onStaggered();
            yield return new WaitForSeconds(profile.staggerTime);
            poise = profile.poise;
            state = BossState.Idle;
            idleTimer = NextIdle();
        }

        IEnumerator AttackRoutine(int index)
        {
            BossAttack attack = profile.attacks[index];
            currentAttack = index;
            float startTime = Time.time;
            double delayRoll = rhythm.NextDouble();
            double delaySize = rhythm.NextDouble();
            currentDelay = 0;
            if (CanDelay(attack.name) && delayRoll < delayChance)
                currentDelay = delayMin + (delayMax - delayMin) * (float)delaySize;
            float windup = attack.windup + currentDelay;

            state = BossState.Windup;
            if (onAttackStarted != null)
                onAttackStarted(index);

            bool launched = false;
            Vector3 leapFrom = transform.position;
            Vector3 leapTo = transform.position;
            Vector3 spot = Vector3.zero;
            float timer = 0;
            while (timer < windup)
            {
                if (attack.kind == BossAttackKind.Leap && timer >= attack.launchTime)
                {
                    if (!launched)
                    {
                        launched = true;
                        leapFrom = transform.position;
                        spot = player.transform.position;
                        Vector3 toPlayer = Flat(spot - transform.position);
                        leapTo = transform.position + toPlayer.normalized * Mathf.Max(0, toPlayer.magnitude - attack.landingReach);
                    }
                    transform.position = Vector3.Lerp(leapFrom, leapTo, (timer - attack.launchTime) / (attack.windup - attack.launchTime));
                }
                else
                {
                    TurnTowardPlayer(profile.windupTurnSpeed, attack.AimAngle());
                }
                timer += Time.deltaTime;
                yield return null;
            }
            if (launched)
                transform.position = leapTo;

            if (health.IsDead())
            {
                state = BossState.Idle;
                currentAttack = -1;
                yield break;
            }

            if (attack.kind == BossAttackKind.Throw)
            {
                spot = player.transform.position;
                Vector3 from = transform.position + Vector3.up * 6f + transform.forward * 1.5f;
                float flight = Vector3.Distance(from, spot) / attack.rockSpeed;
                if (onRockThrown != null)
                    onRockThrown(from, spot, flight);
                state = BossState.Recovery;
                yield return new WaitForSeconds(flight);
            }

            state = BossState.Active;
            bool playerHit = false;
            bool playerDodged = false;
            timer = 0;
            while (timer < attack.activeTime)
            {
                float sweep = Mathf.Lerp(attack.sweepFrom, attack.sweepTo, timer / attack.activeTime);
                bool inside = attack.kind == BossAttackKind.Melee ? IsPlayerInArea(attack, sweep) : IsPlayerNear(spot, attack.spotRadius);
                if (!playerHit && !playerDodged && inside)
                {
                    if (player.health.invulnerable)
                        playerDodged = true;
                    else if (player.health.TakeDamage(attack.damage))
                        playerHit = true;
                }
                timer += Time.deltaTime;
                yield return null;
            }
            string outcome = "Missed";
            if (playerHit)
                outcome = "Hit";
            else if (playerDodged)
                outcome = "Dodged";
            brain.RecordOutcome(index, playerHit);

            if (onAttackResolved != null)
                onAttackResolved(attack.name, outcome, outcome == "Hit" ? attack.damage : 0);

            state = BossState.Recovery;
            if (attack.chainNext >= 0 && rhythm.NextDouble() >= comboStopChance)
            {
                while (Time.time - startTime < attack.chainAt + currentDelay)
                    yield return null;
                StartCoroutine(AttackRoutine(attack.chainNext));
                yield break;
            }

            float end = startTime + windup + attack.activeTime + attack.recovery;
            while (Time.time < end)
                yield return null;

            state = BossState.Idle;
            currentAttack = -1;
            idleTimer = NextIdle();
            strafeDirection = -strafeDirection;
        }

        public bool IsPlayerInArea(BossAttack attack, float middle)
        {
            Vector3 toPlayer = Flat(player.transform.position - transform.position);
            float distance = toPlayer.magnitude;

            if (distance < attack.innerRadius - 0.5f || distance > attack.outerRadius + 0.5f)
                return false;
            if (attack.halfAngle >= 180)
                return true;
            float angle = Vector3.SignedAngle(transform.forward, toPlayer, Vector3.up);
            return Mathf.Abs(Mathf.DeltaAngle(angle, middle)) <= attack.halfAngle;
        }

        bool IsPlayerNear(Vector3 spot, float radius)
        {
            return Flat(player.transform.position - spot).magnitude <= radius + 0.5f;
        }

        float GetDistanceToPlayer()
        {
            return Flat(player.transform.position - transform.position).magnitude;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0;
            return v;
        }

        void TurnTowardPlayer(float degreesPerSecond, float aim)
        {
            Vector3 toPlayer = Flat(player.transform.position - transform.position);
            if (toPlayer == Vector3.zero)
                return;
            Quaternion target = Quaternion.LookRotation(toPlayer) * Quaternion.Euler(0, -aim, 0);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degreesPerSecond * Time.deltaTime);
        }

        void WalkTowardPlayer()
        {
            state = BossState.Walking;
            Vector3 toPlayer = Flat(player.transform.position - transform.position);
            transform.position += toPlayer.normalized * profile.walkSpeed * Time.deltaTime;
        }

        void StepBack()
        {
            state = BossState.BackingOff;
            Vector3 toPlayer = Flat(player.transform.position - transform.position);
            transform.position -= toPlayer.normalized * profile.strafeSpeed * Time.deltaTime;
        }

        void Strafe()
        {
            state = BossState.Strafing;
            Vector3 toPlayer = Flat(player.transform.position - transform.position).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, toPlayer) * strafeDirection;
            transform.position += side * profile.strafeSpeed * Time.deltaTime;
        }
    }
}
