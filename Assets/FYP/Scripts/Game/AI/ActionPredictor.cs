using System;
using UnityEngine;

namespace FYP
{
    public class ActionPredictor : MonoBehaviour
    {
        public TelemetryRecorder telemetry;
        public AttemptManager attempts;
        public BossController boss;

        [Range(0.5f, 1f)]
        [NonSerialized] public float decay = 0.9f;
        [NonSerialized] public float smoothing = 0.1f;

        const float backoffStrength = 3f;

        const float minAnswerSamples = 3f;

        [NonSerialized] public bool predictionEnabled = true;

        public CountTable chain;
        public CountTable chainByCategory;
        public CountTable answers;
        public CountTable answersByCategory;
        public CountTable overall;

        [NonSerialized] public bool hasLastAction;
        PlayerAction lastAction;
        [NonSerialized] public int observedCount;

        int actionCount;
        int categoryCount;
        int waitingForAnswerTo = -1;

        void Awake()
        {
            actionCount = Enum.GetNames(typeof(PlayerAction)).Length;
            categoryCount = Enum.GetNames(typeof(ActionCategory)).Length;
            int attackCount = boss.profile.attacks.Length;

            chain = new CountTable(actionCount, actionCount, decay, smoothing);
            chainByCategory = new CountTable(categoryCount, categoryCount, decay, smoothing);
            answers = new CountTable(attackCount, actionCount, decay, smoothing);
            answersByCategory = new CountTable(attackCount, categoryCount, decay, smoothing);
            overall = new CountTable(1, actionCount, decay, smoothing);

            telemetry.onActionRecorded += OnActionRecorded;
            attempts.onAttemptStarted += OnAttemptStarted;
            boss.onAttackStarted += OnBossAttackStarted;
            boss.onAttackResolved += OnBossAttackResolved;
        }

        void OnActionRecorded(ActionRecord record)
        {
            int action = (int)record.action;
            int category = (int)ActionCategories.Of(record.action);

            if (hasLastAction)
            {
                chain.Add((int)lastAction, action);
                chainByCategory.Add((int)ActionCategories.Of(lastAction), category);
            }
            overall.Add(0, action);
            lastAction = record.action;
            hasLastAction = true;
            observedCount++;

            if (waitingForAnswerTo >= 0)
            {
                answers.Add(waitingForAnswerTo, action);
                answersByCategory.Add(waitingForAnswerTo, category);
                waitingForAnswerTo = -1;
            }
        }

        void OnAttemptStarted(int attempt)
        {
            hasLastAction = false;
            waitingForAnswerTo = -1;
        }

        void OnBossAttackStarted(int attackIndex)
        {
            waitingForAnswerTo = attackIndex;
        }

        void OnBossAttackResolved(string attackName, string outcome, float damage)
        {
            waitingForAnswerTo = -1;
        }

        public float[] GetPrediction()
        {
            if (!predictionEnabled || !hasLastAction)
                return Uniform();

            int row = (int)lastAction;
            int categoryRow = (int)ActionCategories.Of(lastAction);
            return Blend(chain.Predict(row), chain.RowTotal(row), chainByCategory.Predict(categoryRow));
        }

        public bool HasEnoughAnswers(int attackIndex)
        {
            return answersByCategory.RowTotal(attackIndex) >= minAnswerSamples;
        }

        public float[] GetAnswerPrediction(int attackIndex)
        {
            if (!predictionEnabled)
                return Uniform();
            if (!HasEnoughAnswers(attackIndex))
                return GetPrediction();
            return Blend(answers.Predict(attackIndex), answers.RowTotal(attackIndex), answersByCategory.Predict(attackIndex));
        }

        public string GetAnswerSource(int attackIndex)
        {
            if (!predictionEnabled)
                return "off";
            return HasEnoughAnswers(attackIndex) ? "answers" : "chain";
        }

        public float GetDetailWeight(float samples)
        {
            return samples / (samples + backoffStrength);
        }

        float[] Blend(float[] detailed, float detailedSamples, float[] byCategory)
        {
            float weight = GetDetailWeight(detailedSamples);
            float[] share = overall.Predict(0);

            float[] categoryTotal = new float[categoryCount];
            for (int a = 0; a < actionCount; a++)
                categoryTotal[(int)ActionCategories.Of((PlayerAction)a)] += share[a];

            float[] result = new float[actionCount];
            for (int a = 0; a < actionCount; a++)
            {
                int category = (int)ActionCategories.Of((PlayerAction)a);
                float fromCategory = byCategory[category] * share[a] / categoryTotal[category];
                result[a] = weight * detailed[a] + (1 - weight) * fromCategory;
            }
            return result;
        }

        public static int MostLikely(float[] probabilities)
        {
            int best = 0;
            for (int i = 1; i < probabilities.Length; i++)
            {
                if (probabilities[i] > probabilities[best])
                    best = i;
            }
            return best;
        }

        float[] Uniform()
        {
            float[] uniform = new float[actionCount];
            for (int i = 0; i < actionCount; i++)
                uniform[i] = 1f / actionCount;
            return uniform;
        }
    }

    public class CountTable
    {
        [NonSerialized] public int rows;
        [NonSerialized] public int columns;
        public float[,] counts;
        [NonSerialized] public float decay;
        [NonSerialized] public float smoothing;

        public CountTable(int rows, int columns, float decay, float smoothing)
        {
            this.rows = rows;
            this.columns = columns;
            counts = new float[rows, columns];
            this.decay = decay;
            this.smoothing = smoothing;
        }

        public void Add(int row, int column)
        {
            for (int c = 0; c < columns; c++)
                counts[row, c] *= decay;
            counts[row, column] += 1;
        }

        public float RowTotal(int row)
        {
            float total = 0;
            for (int c = 0; c < columns; c++)
                total += counts[row, c];
            return total;
        }

        public float[] Predict(int row)
        {
            float[] probabilities = new float[columns];
            float total = RowTotal(row);
            for (int c = 0; c < columns; c++)
                probabilities[c] = (counts[row, c] + smoothing) / (total + smoothing * columns);
            return probabilities;
        }
    }

    public enum PlayerAction
    {
        LightAttack,
        HeavyAttack,
        DodgeLeft,
        DodgeRight,
        DodgeBack,
        DodgeForward,
        MoveCloser,
        MoveAway,
        UseCover,
        SprintAttack,
        Kick,
        Spell,
        GroundSlam,
        JumpAttack
    }

    public enum ActionCategory
    {
        Attack,
        SideDodge,
        Retreat,
        Approach,
        Defend
    }

    public static class ActionCategories
    {
        public static ActionCategory Of(PlayerAction action)
        {
            switch (action)
            {
                case PlayerAction.LightAttack: return ActionCategory.Attack;
                case PlayerAction.HeavyAttack: return ActionCategory.Attack;
                case PlayerAction.DodgeLeft: return ActionCategory.SideDodge;
                case PlayerAction.DodgeRight: return ActionCategory.SideDodge;
                case PlayerAction.DodgeBack: return ActionCategory.Retreat;
                case PlayerAction.MoveAway: return ActionCategory.Retreat;
                case PlayerAction.DodgeForward: return ActionCategory.Approach;
                case PlayerAction.MoveCloser: return ActionCategory.Approach;
                case PlayerAction.UseCover: return ActionCategory.Defend;
                case PlayerAction.SprintAttack: return ActionCategory.Attack;
                case PlayerAction.Kick: return ActionCategory.Attack;
                case PlayerAction.Spell: return ActionCategory.Attack;
                case PlayerAction.GroundSlam: return ActionCategory.Attack;
                case PlayerAction.JumpAttack: return ActionCategory.Attack;
            }
            return ActionCategory.Defend;
        }
    }
}
