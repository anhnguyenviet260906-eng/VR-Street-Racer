using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRRacing
{
    [Serializable]
    public class RacerProgress
    {
        public string racerName;
        public CarController car;
        public bool isPlayer;
        public int currentLap = 1;
        public int nextCheckpointIndex = 1;
        public int passedCheckpointsTotal;
        public float lapStartTime;
        public float bestLapTime = float.MaxValue;
        public float finishTime = -1f;
        public bool finished;
        public Transform nextCheckpointTransform;

        public float DistanceToNextCheckpoint =>
            (car != null && nextCheckpointTransform != null)
                ? Vector3.Distance(car.transform.position, nextCheckpointTransform.position)
                : float.MaxValue;
    }

    /// <summary>Theo dõi checkpoint, số vòng, thời gian vòng và thứ hạng của từng xe.</summary>
    public class LapManager : MonoBehaviour
    {
        public int totalLaps = 3;
        public Checkpoint[] checkpoints;
        public Vector3[] minimapTrackPoints;
        public List<RacerProgress> racers = new List<RacerProgress>();
        public int TotalRacers => racers.Count;

        public event Action<RacerProgress, int> OnLapCompleted;
        public event Action<RacerProgress> OnRacerFinished;

        public void RegisterRacer(CarController car, string displayName, bool isPlayer)
        {
            if (car == null) return;
            foreach (var r in racers)
                if (r.car == car) return;

            var p = new RacerProgress
            {
                car = car,
                racerName = displayName,
                isPlayer = isPlayer,
                currentLap = 1,
                nextCheckpointIndex = checkpoints != null && checkpoints.Length > 1 ? 1 : 0,
                lapStartTime = Time.time,
                nextCheckpointTransform = GetCheckpointTransform(checkpoints != null && checkpoints.Length > 1 ? 1 : 0)
            };
            racers.Add(p);
        }

        public void ResetAll()
        {
            foreach (var r in racers)
            {
                r.currentLap = 1;
                r.nextCheckpointIndex = checkpoints != null && checkpoints.Length > 1 ? 1 : 0;
                r.passedCheckpointsTotal = 0;
                r.lapStartTime = Time.time;
                r.bestLapTime = float.MaxValue;
                r.finishTime = -1f;
                r.finished = false;
                r.nextCheckpointTransform = GetCheckpointTransform(r.nextCheckpointIndex);
            }
        }

        public void NotifyCheckpoint(CarController car, int cpIndex)
        {
            if (checkpoints == null || checkpoints.Length == 0) return;

            RacerProgress p = null;
            foreach (var r in racers)
                if (r.car == car) { p = r; break; }
            if (p == null || p.finished) return;

            if (cpIndex != p.nextCheckpointIndex) return;

            p.passedCheckpointsTotal++;

            // Nếu vừa qua vạch xuất phát/đích (index 0) sau khi đã đi hết vòng
            if (cpIndex == 0 && p.passedCheckpointsTotal >= checkpoints.Length)
            {
                float lapTime = Time.time - p.lapStartTime;
                if (lapTime > 3f && lapTime < p.bestLapTime)
                    p.bestLapTime = lapTime;
                p.lapStartTime = Time.time;

                if (p.currentLap >= totalLaps)
                {
                    p.finished = true;
                    p.finishTime = Time.time;
                    if (p.isPlayer)
                    {
                        ProceduralSfx.PlayAt(ProceduralSfx.Cheer, car.transform.position, 0.9f);
                        Haptics.Both(0.7f, 0.25f);
                    }
                    OnRacerFinished?.Invoke(p);
                }
                else
                {
                    p.currentLap++;
                    if (p.isPlayer)
                    {
                        ProceduralSfx.PlayAt(ProceduralSfx.BeepHigh, car.transform.position, 0.7f);
                        Haptics.Both(0.35f, 0.1f);
                    }
                    OnLapCompleted?.Invoke(p, p.currentLap);
                }
            }

            p.nextCheckpointIndex = (p.nextCheckpointIndex + 1) % checkpoints.Length;
            p.nextCheckpointTransform = GetCheckpointTransform(p.nextCheckpointIndex);
        }

        public RacerProgress GetPlayerProgress()
        {
            foreach (var r in racers)
                if (r.isPlayer) return r;
            return null;
        }

        public int GetRank(RacerProgress target)
        {
            if (target == null) return 1;
            int rank = 1;
            foreach (var other in racers)
            {
                if (other == target) continue;
                if (IsAhead(other, target)) rank++;
            }
            return rank;
        }

        public List<RacerProgress> GetSortedStandings()
        {
            var sorted = new List<RacerProgress>(racers);
            sorted.Sort((a, b) =>
            {
                if (a == b) return 0;
                return IsAhead(a, b) ? -1 : 1;
            });
            return sorted;
        }

        static bool IsAhead(RacerProgress a, RacerProgress b)
        {
            if (a.finished && !b.finished) return true;
            if (!a.finished && b.finished) return false;
            if (a.finished && b.finished) return a.finishTime < b.finishTime;
            if (a.passedCheckpointsTotal != b.passedCheckpointsTotal)
                return a.passedCheckpointsTotal > b.passedCheckpointsTotal;
            return a.DistanceToNextCheckpoint < b.DistanceToNextCheckpoint;
        }

        Transform GetCheckpointTransform(int idx)
        {
            if (checkpoints == null || idx < 0 || idx >= checkpoints.Length || checkpoints[idx] == null)
                return null;
            return checkpoints[idx].transform;
        }
    }
}
