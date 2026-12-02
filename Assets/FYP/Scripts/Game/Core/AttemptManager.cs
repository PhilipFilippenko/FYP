using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FYP
{
    public enum AttemptResult
    {
        PlayerDied,
        BossDefeated,
        Restarted,
        Quit
    }

    public class AttemptManager : MonoBehaviour
    {
        public FYPPlayerController player;
        public Health boss;
        const float restartDelay = 5f;

        [NonSerialized] public int attemptNumber;
        [NonSerialized] public bool attemptActive;
        float attemptStartTime;

        public Action<int> onAttemptStarted;
        public Action<int, AttemptResult, float> onAttemptEnded;

        Vector3 playerStartPosition;
        Quaternion playerStartRotation;
        Vector3 bossStartPosition;
        Quaternion bossStartRotation;

        void Start()
        {
            playerStartPosition = player.transform.position;
            playerStartRotation = player.transform.rotation;
            bossStartPosition = boss.transform.position;
            bossStartRotation = boss.transform.rotation;

            player.health.onDied += OnPlayerDied;
            boss.onDied += OnBossDied;

            StartAttempt();
        }

        void Update()
        {
            if (Keyboard.current.rKey.wasPressedThisFrame && attemptActive)
            {
                EndAttempt(AttemptResult.Restarted);
                RestartAttempt();
            }
        }

        void OnApplicationQuit()
        {
            if (attemptActive)
                EndAttempt(AttemptResult.Quit);
        }

        public void ForceRestart()
        {
            if (!attemptActive)
                return;
            EndAttempt(AttemptResult.Restarted);
            RestartAttempt();
        }

        public float GetTimeInAttempt()
        {
            return Time.time - attemptStartTime;
        }

        void OnPlayerDied()
        {
            if (!attemptActive)
                return;
            EndAttempt(AttemptResult.PlayerDied);
            Invoke(nameof(RestartAttempt), restartDelay);
        }

        void OnBossDied()
        {
            if (!attemptActive)
                return;
            EndAttempt(AttemptResult.BossDefeated);
            Invoke(nameof(RestartAttempt), restartDelay);
        }

        void StartAttempt()
        {
            attemptNumber++;
            attemptStartTime = Time.time;
            attemptActive = true;

            if (onAttemptStarted != null)
                onAttemptStarted(attemptNumber);
        }

        void EndAttempt(AttemptResult result)
        {
            float duration = GetTimeInAttempt();
            attemptActive = false;

            if (onAttemptEnded != null)
                onAttemptEnded(attemptNumber, result, duration);
        }

        void RestartAttempt()
        {
            CancelInvoke();
            player.ResetForAttempt(playerStartPosition, playerStartRotation);
            boss.transform.position = bossStartPosition;
            boss.transform.rotation = bossStartRotation;
            boss.ResetHealth();
            StartAttempt();
        }
    }
}
