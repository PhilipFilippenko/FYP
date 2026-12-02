using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FYP
{
    public enum BossMode
    {
        Adaptive,
        StaticFSM
    }

    public class BossBrain : MonoBehaviour
    {
        [NonSerialized] public BossMode mode = BossMode.Adaptive;
        public BossProfile profile;
        public ActionPredictor predictor;
        public TelemetryRecorder telemetry;
        public AttemptManager attempts;

        const int randomSeed = 12345;

        [Range(0f, 1f)]
        const float explorationChance = 0.1f;

        const float angleSafetyMargin = 20f;
        const float repeatPenalty = 0.08f;
        const int repeatMemory = 4;
        const float outcomePrior = 2f;
        const float outcomeDecay = 0.9f;

        float[] utilities;
        [NonSerialized] public int lastChoice = -1;
        string lastReason = "";

        System.Random random;
        readonly List<int> recent = new List<int>();
        int fsmStep;
        string decisionsFile;
        float[] outcomeHits;
        float[] outcomeTries;

        void Awake()
        {
            random = new System.Random(randomSeed);
            utilities = new float[profile.attacks.Length];
            outcomeHits = new float[profile.attacks.Length];
            outcomeTries = new float[profile.attacks.Length];
        }

        bool LearnsOutcomes()
        {
            return mode != BossMode.StaticFSM && predictor.predictionEnabled;
        }

        public void RecordOutcome(int attack, bool hit)
        {
            outcomeHits[attack] = outcomeHits[attack] * outcomeDecay + (hit ? 1 : 0);
            outcomeTries[attack] = outcomeTries[attack] * outcomeDecay + 1;
        }

        void Start()
        {
            if (!telemetry.writeCsv)
                return;

            decisionsFile = telemetry.filePrefix + "_boss_decisions.csv";
            string header = "participant,attempt,time_in_attempt,mode,prediction_on,distance,angle,chain_predicted_action,chain_probability,chosen_attack,reason,expected_answer,answer_probability,answer_source";
            foreach (BossAttack attack in profile.attacks)
                header += ",utility_" + attack.name;
            File.WriteAllText(decisionsFile, header + "\n");
        }

        public void ResetForAttempt()
        {
            fsmStep = 0;
            recent.Clear();
            lastChoice = -1;
            lastReason = "";
        }

        public bool CanReach(BossAttack attack, float distance, float angle)
        {
            if (attack.chainOnly)
                return false;
            if (distance < attack.innerRadius || distance > attack.outerRadius)
                return false;
            if (attack.halfAngle >= 180 || attack.HalfRange() >= 180)
                return true;
            float turn = profile.windupTurnSpeed * attack.windup;
            float offAim = Mathf.Abs(Mathf.DeltaAngle(angle, attack.AimAngle())) - turn;
            return offAim <= attack.HalfRange() - angleSafetyMargin;
        }

        public int ChooseAttack(float distance, float angle)
        {
            List<int> usable = new List<int>();
            for (int i = 0; i < profile.attacks.Length; i++)
            {
                if (CanReach(profile.attacks[i], distance, angle))
                    usable.Add(i);
            }
            if (usable.Count == 0)
                return -1;

            for (int i = 0; i < profile.attacks.Length; i++)
            {
                float[] answer = predictor.GetAnswerPrediction(i);
                utilities[i] = 0;
                for (int a = 0; a < answer.Length; a++)
                    utilities[i] += answer[a] * profile.attacks[i].counters.Get((PlayerAction)a);
                if (LearnsOutcomes())
                    utilities[i] = (outcomeHits[i] + outcomePrior * utilities[i]) / (outcomeTries[i] + outcomePrior);
            }

            int choice;
            if (mode == BossMode.StaticFSM)
            {
                choice = usable[fsmStep % usable.Count];
                fsmStep++;
                lastReason = "fsm cycle";
            }
            else
            {
                choice = usable[0];
                foreach (int i in usable)
                {
                    if (Scored(i) > Scored(choice))
                        choice = i;
                }
                lastReason = "best utility";

                double roll = random.NextDouble();
                int randomPick = usable[random.Next(usable.Count)];
                if (roll < explorationChance)
                {
                    choice = randomPick;
                    lastReason = "exploration";
                }
            }

            lastChoice = choice;
            recent.Add(choice);
            if (recent.Count > repeatMemory)
                recent.RemoveAt(0);
            LogDecision(distance, angle, choice);
            return choice;
        }

        float Scored(int attack)
        {
            int repeats = 0;
            foreach (int r in recent)
            {
                if (r == attack)
                    repeats++;
            }
            return utilities[attack] - repeatPenalty * repeats;
        }

        void LogDecision(float distance, float angle, int choice)
        {
            if (decisionsFile == null)
                return;

            float[] chain = predictor.GetPrediction();
            int predicted = ActionPredictor.MostLikely(chain);
            float[] answer = predictor.GetAnswerPrediction(choice);
            string source = predictor.GetAnswerSource(choice);
            int expected = ActionPredictor.MostLikely(answer);

            string line = telemetry.participantId + "," + attempts.attemptNumber + "," + TelemetryRecorder.ToText(attempts.GetTimeInAttempt())
                + "," + mode + "," + predictor.predictionEnabled + "," + TelemetryRecorder.ToText(distance) + "," + TelemetryRecorder.ToText(angle)
                + "," + (PlayerAction)predicted + "," + TelemetryRecorder.ToText(chain[predicted])
                + "," + profile.attacks[choice].name + "," + lastReason
                + "," + (PlayerAction)expected + "," + TelemetryRecorder.ToText(answer[expected]) + "," + source;
            foreach (float utility in utilities)
                line += "," + TelemetryRecorder.ToText(utility);
            File.AppendAllText(decisionsFile, line + "\n");
        }
    }
}
