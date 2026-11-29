using UnityEngine;
using Caos.Dungeon;
using Caos.Maps;
using Caos.Net;

namespace Caos.UI
{
    /// <summary>
    /// Pantalla única de resultados al terminar una partida. Lee la
    /// instantánea que dejó el director activo; no escribe Time.timeScale,
    /// no lanza eventos y no envía nada por red.
    /// </summary>
    public class CaosResultsScreen : MonoBehaviour
    {
        CaosMatchResult _result;
        ArenaDirector _arena;
        DungeonDirector _dungeon;
        ChaosExpressMission _express;

        CaosShellUI.Styles _styles;
        GUIStyle _titleStyle;
        GUIStyle _gradeStyle;
        GUIStyle _scoreStyle;
        GUIStyle _labelStyle;
        GUIStyle _valueStyle;
        GUIStyle _hintStyle;
        GUIStyle _buttonStyle;

        void Update()
        {
            if (_result != null || CaosShell.IsBlocked) return;

            if (_arena == null) _arena = FindFirstObjectByType<ArenaDirector>();
            if (_dungeon == null) _dungeon = FindFirstObjectByType<DungeonDirector>();
            if (_express == null) _express = FindFirstObjectByType<ChaosExpressMission>();

            if (_arena != null && _arena.Finished) _result = FromArena();
            else if (_dungeon != null && _dungeon.Finished) _result = FromDungeon();
            else if (_express != null && _express.Finished) _result = FromExpress();

            if (_result == null) return;
            _result.Finish();
            Debug.Log($"[Caos] Resultados: modo={_result.Mode} victoria={_result.Victory} " +
                      $"tiempo={CaosMatchResult.FormatTime(_result.Elapsed)} " +
                      $"bajas={_result.Kills} daño={_result.DamageDealt:0}/{_result.DamageTaken:0} " +
                      $"puntaje={_result.Score} nota={_result.Grade} " +
                      $"récord={_result.BestScore} nuevo={_result.NewRecord}");
        }

        CaosMatchResult FromArena()
        {
            return new CaosMatchResult
            {
                Mode = "Arena",
                Victory = _arena.Victory,
                Reason = _arena.Victory ? "Los tres jefes han caído." : "Has caído en combate.",
                Elapsed = _arena.Elapsed,
                Kills = _arena.Kills,
                Deaths = _arena.Victory ? 0 : 1,
                DamageDealt = _arena.DamageDealt,
                DamageTaken = _arena.DamageTaken,
                BossesDefeated = _arena.BossesDefeated,
                BossesTotal = _arena.BossesTotal,
                Loadout = $"{_arena.Weapon} Nv{_arena.WeaponTier} · {_arena.ElementLabel}",
                NetworkGame = CaosSession.NetworkGame
            };
        }

        CaosMatchResult FromDungeon()
        {
            return new CaosMatchResult
            {
                Mode = "Mazmorra",
                Victory = _dungeon.Victory,
                Reason = _dungeon.Victory
                    ? "Recorrido completo y botín asegurado."
                    : "La run terminó antes de la salida.",
                Elapsed = _dungeon.Elapsed,
                Kills = _dungeon.LocalKills,
                Deaths = _dungeon.Deaths,
                DamageDealt = _dungeon.DamageDealt,
                DamageTaken = _dungeon.DamageTaken,
                Coins = _dungeon.State != null ? _dungeon.State.Coins : 0,
                RoomsCleared = _dungeon.State != null ? _dungeon.State.RoomsCleared : 0,
                TotalRooms = _dungeon.TotalRooms,
                BossesDefeated = _dungeon.Victory ? 1 : 0,
                BossesTotal = 1,
                Objectives = _dungeon.State != null
                    ? "Reliquias: " + _dungeon.State.RelicsText : "",
                Loadout = _dungeon.Variant != null
                    ? $"{_dungeon.Variant.Name} · semilla {_dungeon.Seed}" : $"Semilla {_dungeon.Seed}",
                Seed = _dungeon.Seed.ToString(),
                NetworkGame = CaosSession.NetworkGame
            };
        }

        CaosMatchResult FromExpress()
        {
            return new CaosMatchResult
            {
                Mode = "Caos Express",
                Victory = _express.Victory,
                Reason = _express.Victory
                    ? "Pedidos entregados y jefe derrotado."
                    : _express.LoseReason,
                Elapsed = _express.Elapsed,
                Kills = _express.MonstersKilled,
                Deaths = _express.Deaths,
                DamageDealt = _express.DamageDealt,
                DamageTaken = _express.DamageTaken,
                BossesDefeated = _express.Victory ? 1 : 0,
                BossesTotal = 1,
                Objectives = _express.ObjectiveSummary,
                Loadout = "Martillo",
                NetworkGame = CaosSession.NetworkGame
            };
        }

        void OnGUI()
        {
            if (_result == null || CaosShell.IsBlocked) return;
            EnsureStyles();

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.68f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;

            float scale, offsetX, offsetY;
            CaosShellUI.ComputeScale(out scale, out offsetX, out offsetY);
            Matrix4x4 matrix = CaosShellUI.Begin(scale, offsetX, offsetY);
            try { DrawPanel(); }
            finally { CaosShellUI.Restore(matrix); }
        }

        void DrawPanel()
        {
            var panel = new Rect(420f, 180f, 1080f, 700f);
            GUI.Box(panel, GUIContent.none, _styles.Panel);

            Color previous = GUI.color;
            GUI.color = _result.Victory ? CaosShellUI.Gold : CaosShellUI.Coral;
            GUI.Label(new Rect(panel.x + 56f, panel.y + 32f, 700f, 76f),
                _result.Victory ? "¡VICTORIA!" : "DERROTA", _titleStyle);
            GUI.color = previous;

            GUI.Label(new Rect(panel.x + 58f, panel.y + 106f, 700f, 30f),
                _result.Mode.ToUpperInvariant(), _hintStyle);
            if (!string.IsNullOrEmpty(_result.Reason))
                GUI.Label(new Rect(panel.x + 58f, panel.y + 146f, 700f, 36f),
                    _result.Reason, _labelStyle);

            GUI.color = _result.Victory ? CaosShellUI.Gold : CaosShellUI.Coral;
            GUI.Label(new Rect(panel.x + 780f, panel.y + 26f, 240f, 150f),
                _result.Grade, _gradeStyle);
            GUI.color = previous;
            GUI.Label(new Rect(panel.x + 700f, panel.y + 166f, 320f, 52f),
                $"PUNTAJE  {_result.Score}", _scoreStyle);

            GUI.color = new Color(1f, 1f, 1f, 0.18f);
            GUI.DrawTexture(new Rect(panel.x + 56f, panel.y + 216f, 968f, 2f),
                Texture2D.whiteTexture);
            GUI.color = previous;

            float leftX = panel.x + 56f;
            float rightX = panel.x + 564f;
            StatRow(new Rect(leftX, panel.y + 240f, 460f, 42f), "TIEMPO",
                CaosMatchResult.FormatTime(_result.Elapsed));
            StatRow(new Rect(leftX, panel.y + 296f, 460f, 42f), "BAJAS",
                _result.Kills.ToString());
            StatRow(new Rect(leftX, panel.y + 352f, 460f, 42f), "DAÑO INFLIGIDO",
                _result.DamageDealt.ToString("0"));
            StatRow(new Rect(leftX, panel.y + 408f, 460f, 42f), "DAÑO RECIBIDO",
                _result.DamageTaken.ToString("0"));

            StatRow(new Rect(rightX, panel.y + 240f, 460f, 42f), "JEFES",
                $"{_result.BossesDefeated}/{_result.BossesTotal}");
            StatRow(new Rect(rightX, panel.y + 296f, 460f, 42f), "SALAS",
                _result.TotalRooms > 0 ? $"{_result.RoomsCleared}/{_result.TotalRooms}" : "—");
            StatRow(new Rect(rightX, panel.y + 352f, 460f, 42f), "MONEDAS",
                _result.Coins > 0 ? _result.Coins.ToString() : "—");
            StatRow(new Rect(rightX, panel.y + 408f, 460f, 42f), "CAÍDAS",
                _result.Deaths.ToString());

            if (!string.IsNullOrEmpty(_result.Objectives))
                GUI.Label(new Rect(leftX, panel.y + 470f, 968f, 34f),
                    _result.Objectives, _labelStyle);
            if (!string.IsNullOrEmpty(_result.Loadout))
                GUI.Label(new Rect(leftX, panel.y + 506f, 968f, 34f),
                    _result.Loadout, _labelStyle);

            GUI.Label(new Rect(leftX, panel.y + 548f, 968f, 34f),
                _result.NewRecord
                    ? $"NUEVO RÉCORD · MEJOR PUNTAJE {_result.BestScore}"
                    : $"MEJOR PUNTAJE {_result.BestScore}", _hintStyle);

            var retry = new Rect(leftX, panel.y + 606f, 460f, 56f);
            var back = new Rect(rightX, panel.y + 606f, 460f, 56f);
            if (GUI.Button(retry, "REINTENTAR", _buttonStyle)) Retry();
            if (GUI.Button(back, _arena != null ? "VOLVER AL MENÚ" : "VOLVER AL LOBBY",
                    _buttonStyle)) Back();

            GUI.Label(new Rect(leftX, panel.y + 668f, 968f, 24f),
                CaosSession.NetworkGame
                    ? "El anfitrión decide cuándo se acaba la partida."
                    : "Pulsa R para repetir.", _hintStyle);
        }

        void StatRow(Rect rect, string label, string value)
        {
            GUI.Label(new Rect(rect.x, rect.y, rect.width * 0.52f, rect.height), label, _labelStyle);
            GUI.Label(new Rect(rect.x + rect.width * 0.52f, rect.y, rect.width * 0.48f, rect.height),
                value, _valueStyle);
        }

        void Retry()
        {
            if (_arena != null) _arena.Restart();
            else if (_dungeon != null) _dungeon.Restart();
            else if (_express != null) _express.Restart();
        }

        void Back()
        {
            if (_arena != null) _arena.ReturnToMenu();
            else if (_dungeon != null) _dungeon.ReturnToMenu();
            else if (_express != null) _express.ReturnToLobby();
        }

        void EnsureStyles()
        {
            if (_styles != null) return;
            _styles = CaosShellUI.GetStyles();

            _titleStyle = new GUIStyle(_styles.Title) { fontSize = 54 };
            _gradeStyle = new GUIStyle(_styles.Title)
            {
                fontSize = 132,
                alignment = TextAnchor.MiddleCenter
            };
            _scoreStyle = new GUIStyle(_styles.Subtitle)
            {
                fontSize = 40,
                alignment = TextAnchor.MiddleRight
            };
            _labelStyle = new GUIStyle(_styles.CardBody) { fontSize = 22 };
            _valueStyle = new GUIStyle(_styles.CardBody)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            _hintStyle = new GUIStyle(_styles.Hint) { fontSize = 18 };
            _buttonStyle = new GUIStyle(_styles.Button) { fontSize = 22 };
        }
    }
}
