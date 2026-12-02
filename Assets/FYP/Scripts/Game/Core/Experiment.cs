using System;
using System.IO;
using UnityEngine;

namespace FYP
{
    [DefaultExecutionOrder(-2000)]
    public class Experiment : MonoBehaviour
    {
        [Header("Boss")]
        public BossMode bossMode = BossMode.Adaptive;
        public bool prediction = true;

        [Header("Participant")]
        public string participantId = "";

        [Header("Bot")]
        public bool botPlays;
        const int botSeed = 1;
        const int botAttempts = 10;
        public bool stopWhenDone = true;

        const float frameTime = 1f / 60f;
        const float maxAttemptTime = 240f;

        BossController boss;
        AttemptManager attempts;
        string decisions = "";
        string results = "";
        int finished;
        int wins;
        float totalDamage;

        string GetRunName()
        {
            string name = "BOT_" + bossMode;
            if (!prediction)
                name += "_NoPrediction";
            return name + "_s" + botSeed;
        }

        void Awake()
        {
            boss = FindFirstObjectByType<BossController>();
            attempts = GetComponent<AttemptManager>();
            TelemetryRecorder telemetry = GetComponent<TelemetryRecorder>();
            GetComponent<BossBrain>().mode = bossMode;
            GetComponent<ActionPredictor>().predictionEnabled = prediction;
            if (participantId != "")
                telemetry.participantId = participantId;
            if (!botPlays)
                return;

            telemetry.participantId = GetRunName();
            Time.captureDeltaTime = frameTime;
            FYPPlayerController player = FindFirstObjectByType<FYPPlayerController>();
            PlayerBot bot = gameObject.AddComponent<PlayerBot>();
            bot.player = player;
            bot.boss = boss;
            bot.Init(botSeed);
            player.bot = bot;

            boss.onAttackStarted += OnBossAttack;
            attempts.onAttemptEnded += OnAttemptEnded;
        }

        void OnDisable()
        {
            if (botPlays)
                Time.captureDeltaTime = 0;
        }

        void Update()
        {
            if (botPlays && attempts.attemptActive && attempts.GetTimeInAttempt() > maxAttemptTime)
                attempts.ForceRestart();
        }

        void OnBossAttack(int attack)
        {
            int frame = Mathf.RoundToInt(attempts.GetTimeInAttempt() / frameTime);
            decisions += attempts.attemptNumber + ":" + frame + ":" + attack + ";";
        }

        void OnAttemptEnded(int attempt, AttemptResult result, float duration)
        {
            finished++;
            if (result == AttemptResult.BossDefeated)
                wins++;
            Health bossHealth = boss.GetComponent<Health>();
            float damage = bossHealth.maxHealth - bossHealth.currentHealth;
            totalDamage += damage;
            string time = duration.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            results += attempt + "," + result + "," + time + "," + damage.ToString("0") + "\n";
            if (finished >= botAttempts)
                Finish();
        }

        void Finish()
        {
            int hash = 17;
            foreach (char c in decisions)
                hash = hash * 31 + c;
            string summary = GetRunName() + " attempts=" + finished + " wins=" + wins + " avgBossDamage=" + (totalDamage / finished).ToString("0") + " decisionsHash=" + hash.ToString("X8");
            Debug.Log("[Bot] " + summary + "\n" + results);

            string folder = Path.Combine(Application.persistentDataPath, "FYP_Telemetry");
            Directory.CreateDirectory(folder);
            string file = GetRunName() + "_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_bot.txt";
            File.WriteAllText(Path.Combine(folder, file), summary + "\nattempt,result,duration,boss_damage\n" + results + "decisions " + decisions + "\n");

            boss.onAttackStarted -= OnBossAttack;
            attempts.onAttemptEnded -= OnAttemptEnded;
            enabled = false;
            if (!stopWhenDone)
                return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    [DefaultExecutionOrder(-50)]
    public class PlayerBot : MonoBehaviour
    {
        public FYPPlayerController player;
        public BossController boss;
        const float reactionTime = 0.3f;
        const float rollLead = 0.12f;
        const float rollReserve = 25f;
        const float readHoldChance = 0.5f;
        const float attackRange = 2.8f;
        const float sprintFrom = 10f;
        const float tiredBelow = 25f;
        const float restedAbove = 70f;

        [NonSerialized] public Vector2 move;
        [NonSerialized] public bool sprint;
        [NonSerialized] public bool heavyHeld;

        System.Random random;
        FYPPlayerController.Command pending;
        bool lockOnPress;
        int threatAttack = -1;
        float threatSeenAt;
        float threatHitAt;
        bool threatOpen;

        FYPPlayerController.Command[] pattern =
        {
            FYPPlayerController.Command.Light,
            FYPPlayerController.Command.Light,
            FYPPlayerController.Command.Light,
            FYPPlayerController.Command.Heavy,
        };
        Vector2[] rolls = { new Vector2(0, 1), new Vector2(0, 1), new Vector2(-1, 0), new Vector2(1, 0), new Vector2(-1, 0) };
        int step;
        bool tired;

        public void Init(int seed)
        {
            random = new System.Random(seed);
            boss.onAttackStarted += OnBossAttackStarted;
        }

        void OnDestroy()
        {
            if (boss != null)
                boss.onAttackStarted -= OnBossAttackStarted;
        }

        void OnBossAttackStarted(int index)
        {
            BossAttack attack = boss.profile.attacks[index];
            threatAttack = index;
            threatSeenAt = Time.time;
            threatHitAt = Time.time + attack.windup;
            if (attack.kind == BossAttackKind.Throw)
                threatHitAt += Mathf.Sqrt(Distance() * Distance() + 36f) / attack.rockSpeed;
            bool readsHold = random.NextDouble() < readHoldChance;
            if (boss.currentDelay > 0 && readsHold)
                threatHitAt += boss.currentDelay;
            threatOpen = true;
        }

        public FYPPlayerController.Command TakeCommand()
        {
            FYPPlayerController.Command command = pending;
            pending = FYPPlayerController.Command.None;
            return command;
        }

        public bool TakeLockOnPress()
        {
            bool pressed = lockOnPress;
            lockOnPress = false;
            return pressed;
        }

        void Press(FYPPlayerController.Command command)
        {
            pending = command;
        }

        float Distance()
        {
            Vector3 offset = boss.transform.position - player.transform.position;
            offset.y = 0;
            return offset.magnitude;
        }

        bool ThreatPending()
        {
            return threatOpen && Time.time < threatHitAt + 0.2f;
        }

        bool BossOpen()
        {
            if (ThreatPending())
                return false;
            if (boss.state == BossState.Recovery || boss.state == BossState.Staggered || boss.state == BossState.Idle)
                return true;
            if (boss.state == BossState.Walking || boss.state == BossState.Strafing || boss.state == BossState.BackingOff)
                return true;
            return false;
        }

        bool CanSpend(float cost)
        {
            return player.stamina - cost >= rollReserve;
        }

        bool RollDue()
        {
            if (!threatOpen || Time.time < Mathf.Max(threatSeenAt + reactionTime, threatHitAt - rollLead))
                return false;
            BossAttack attack = boss.profile.attacks[threatAttack];
            bool stillComing = boss.currentAttack == threatAttack && boss.state == BossState.Windup;
            if (attack.kind != BossAttackKind.Melee || boss.IsPlayerInArea(attack, attack.AimAngle()))
            {
                threatOpen = false;
                return true;
            }
            if (!stillComing)
                threatOpen = false;
            return false;
        }

        void Update()
        {
            move = Vector2.zero;
            sprint = false;
            heavyHeld = false;
            if (player.health.IsDead())
                return;
            if (boss.state == BossState.Dormant)
            {
                move = new Vector2(0, 1);
                if (!player.isLockedOn)
                    lockOnPress = true;
                return;
            }

            if (!player.isLockedOn)
                lockOnPress = true;

            if (RollDue())
            {
                move = rolls[random.Next(rolls.Length)];
                Press(FYPPlayerController.Command.Dodge);
                return;
            }

            if (player.stamina < tiredBelow)
                tired = true;
            else if (player.stamina > restedAbove)
                tired = false;

            if (Distance() > attackRange)
            {
                move = new Vector2(0, 1);
                sprint = Distance() > sprintFrom && !ThreatPending() && player.stamina > 50;
                return;
            }

            if (player.isBusy || !BossOpen())
                return;

            if (boss.state == BossState.Staggered)
            {
                if (!boss.criticalTaken)
                    Press(FYPPlayerController.Command.Light);
                else if (player.GetSlamCooldownLeft() <= 0)
                    Press(FYPPlayerController.Command.Slam);
                else if (CanSpend(15))
                    Press(FYPPlayerController.Command.Light);
                return;
            }

            if (tired)
                return;
            FYPPlayerController.Command next = pattern[step];
            float cost = player.lightCombo[0].staminaCost;
            if (next == FYPPlayerController.Command.Heavy)
                cost = player.heavyCombo[0].staminaCost;
            if (!CanSpend(cost))
                return;
            Press(next);
            step = (step + 1) % pattern.Length;
        }
    }
}
