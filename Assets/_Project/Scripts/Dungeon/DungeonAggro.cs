using System.Collections.Generic;
using UnityEngine;
using Caos.Maps;

namespace Caos.Dungeon
{
    /// <summary>
    /// Sesgo de agro de la mazmorra. Cada cliente simula sus propios enemigos y
    /// sólo conoce con autoridad las bajas de su jugador local; sin añadir un
    /// campo al protocolo, esa racha aumenta el peso de dicho jugador al elegir
    /// objetivo. Es una ventaja, no un imán: los compañeros siguen siendo
    /// candidatos y la elección se reparte con una ruleta ponderada.
    /// </summary>
    public static class DungeonAggro
    {
        /// <summary>Ventaja por baja. Tres bajas ya se notan sin monopoly.</summary>
        public const float PerKill = 0.22f;

        /// <summary>Tope para que la racha no se vuelva un imán absoluto.</summary>
        public const float MaxKillBonus = 1.1f;

        /// <summary>Inercia del objetivo actual: evita cambiar de presa cada frame.</summary>
        public const float CurrentTargetBias = 0.18f;

        /// <summary>Cadencia de decisión por criatura, en segundos.</summary>
        public const float DecisionInterval = 1.1f;

        /// <summary>Ventaja de targeting que recibe quien lleva más bajas.</summary>
        public static float KillBonus(int kills)
        {
            if (kills <= 0) return 0f;
            return Mathf.Min(MaxKillBonus, kills * PerKill);
        }

        /// <summary>
        /// Los compañeros lejanos siguen siendo válidos, pero pesan menos.
        /// Nunca devuelve cero para no eliminarlos de la ruleta.
        /// </summary>
        public static float DistanceFactor(float distance)
        {
            if (distance <= 4f) return 1f;
            return 1f / (1f + (distance - 4f) * 0.06f);
        }

        /// <summary>
        /// Ruleta ponderada. Devuelve -1 si no hay pesos válidos; `roll` viene
        /// de UnityEngine.Random.value y se recibe como parámetro para poder
        /// probar la distribución sin depender del azar del editor.
        /// </summary>
        public static int PickTarget(IList<float> weights, float roll)
        {
            if (weights == null || weights.Count == 0) return -1;

            float total = 0f;
            for (int i = 0; i < weights.Count; i++)
                total += Mathf.Max(0f, weights[i]);
            if (total <= 0f) return 0;

            float ticket = Mathf.Clamp01(roll) * total;
            if (ticket >= total) ticket = total - 0.0001f;

            float accumulated = 0f;
            for (int i = 0; i < weights.Count; i++)
            {
                accumulated += Mathf.Max(0f, weights[i]);
                if (ticket < accumulated) return i;
            }
            return weights.Count - 1;
        }

        /// <summary>
        /// Selector reutilizable por monstruos, jefes y lanzadores. Mantiene el
        /// objetivo entre decisiones y vuelve al jugador local en cuanto la
        /// racha de bajas se agota o no hay compañeros visibles.
        /// </summary>
        public sealed class Picker
        {
            const int MaxCandidates = 5;

            readonly Transform[] _targets = new Transform[MaxCandidates];
            readonly float[] _weights = new float[MaxCandidates];
            int _current = -1;
            float _nextDecision;
            static float _lastSwitchLog;

            public Transform Current => _current >= 0 && _current < MaxCandidates
                ? _targets[_current] : null;

            public bool CurrentIsLocal => _current == 0 && _targets[0] != null;

            /// <summary>
            /// Elige a quién perseguir. Con cero bajas conserva el comportamiento
            /// clásico: todos los enemigos van al jugador local.
            /// </summary>
            public Transform Choose(Transform enemy, Transform localPlayer,
                int localKills, float now)
            {
                if (localPlayer == null) return null;

                if (localKills <= 0)
                {
                    ResetTo(localPlayer);
                    return localPlayer;
                }

                if (Current != null && now < _nextDecision) return Current;
                _nextDecision = now + DecisionInterval;

                int count = 0;
                _targets[count] = localPlayer;
                _weights[count] = (1f + KillBonus(localKills)) *
                    DistanceFactor(Vector3.Distance(enemy.position, localPlayer.position));
                if (_current == count) _weights[count] += CurrentTargetBias;
                count++;

                ChaosRemotePlayer[] remotes =
                    UnityEngine.Object.FindObjectsByType<ChaosRemotePlayer>(
                        FindObjectsSortMode.None);
                for (int i = 0; i < remotes.Length && count < MaxCandidates; i++)
                {
                    Transform remote = remotes[i] != null ? remotes[i].transform : null;
                    if (remote == null) continue;

                    _targets[count] = remote;
                    _weights[count] = DistanceFactor(
                        Vector3.Distance(enemy.position, remote.position));
                    if (_current == count) _weights[count] += CurrentTargetBias;
                    count++;
                }

                for (int i = count; i < MaxCandidates; i++)
                {
                    _targets[i] = null;
                    _weights[i] = 0f;
                }

                int previous = _current;
                int picked = PickTarget(_weights, Random.value);
                if (picked < 0 || picked >= count) picked = 0;
                _current = picked;
                if (picked != previous && picked != 0 && Time.time - _lastSwitchLog > 5f)
                {
                    _lastSwitchLog = Time.time;
                    Debug.Log($"[Caos] Agro de mazmorra: enemigo persigue a " +
                        $"{_targets[picked].name} tras {localKills} bajas locales");
                }
                return _targets[picked];
            }

            void ResetTo(Transform localPlayer)
            {
                if (_targets[0] != localPlayer)
                {
                    _current = 0;
                    _nextDecision = 0f;
                }
                _targets[0] = localPlayer;
                for (int i = 1; i < MaxCandidates; i++)
                {
                    _targets[i] = null;
                    _weights[i] = 0f;
                }
                _current = 0;
            }
        }
    }
}
