using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using Caos.Dungeon;
using Caos.Maps;
using Caos.Net;
using Caos.Player;

namespace Caos.UI
{
    /// <summary>
    /// Lobby de la sala: CREAR SALA genera un código CAOS-XXXXXXXXXX para la
    /// LAN y muestra además IP pública:PUERTO para Internet. UNIRSE acepta
    /// código, IP:PUERTO o DDNS:PUERTO. El host decide cuándo arranca la misión.
    /// </summary>
    public class CaosLobby : MonoBehaviour
    {
        const string MissionSceneName = "ChaosExpress";
        const string DungeonSceneName = "Dungeon";
        const string MenuSceneName = "Menu";

        CaosNetPeer _peer;
        string _joinText = string.Empty;
        string _name = "Jugador";
        string _status = "Crea una sala o escribe el código/IP de tu amigo.";
        string _chatText = string.Empty;
        string _publicIp = string.Empty;
        string _publicStatus = "IP pública: no consultada.";
        string _outsidePortText = "7777";
        bool _fetchingPublicIp;
        readonly List<string> _chat = new List<string>();
        bool _started;
        bool _autoStart;
        bool _autoDungeon;

        GUIStyle _titleStyle;
        GUIStyle _labelStyle;
        GUIStyle _buttonStyle;
        GUIStyle _smallStyle;

        void Start()
        {
            _peer = CaosNetPeer.Instance != null
                ? CaosNetPeer.Instance
                : FindFirstObjectByType<CaosNetPeer>();
            if (_peer == null)
            {
                var go = new GameObject("CaosNetPeer");
                _peer = go.AddComponent<CaosNetPeer>();
            }

            _name = string.IsNullOrWhiteSpace(CaosSession.LocalName) ? "Jugador" : CaosSession.LocalName;
            _peer.DisplayName = _name;
            _peer.MessageReceived -= OnMessage;
            _peer.MessageReceived += OnMessage;

            var args = Environment.GetCommandLineArgs();
            _autoStart = Array.IndexOf(args, "-autostart") >= 0;
            _autoDungeon = Array.IndexOf(args, "-dungeon") >= 0;

            if (Array.IndexOf(args, "-host") >= 0) CreateRoom();

            if (CaosRoomCode.TryParseCommandLine(out string host, out int port))
            {
                _joinText = CaosRoomCode.Build(host, port);
                Join(host, port);
            }
        }

        void OnDestroy()
        {
            if (_peer != null) _peer.MessageReceived -= OnMessage;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.zKey.wasPressedThisFrame) SelectWeapon(ArenaWeaponKind.Espada);
                if (keyboard.xKey.wasPressedThisFrame) SelectWeapon(ArenaWeaponKind.Pistola);
                if (_peer != null && _peer.IsHost)
                {
                    if (keyboard.digit1Key.wasPressedThisFrame) SelectDungeonVariant(0);
                    if (keyboard.digit2Key.wasPressedThisFrame) SelectDungeonVariant(1);
                    if (keyboard.digit3Key.wasPressedThisFrame) SelectDungeonVariant(2);
                    if (keyboard.digit4Key.wasPressedThisFrame) SelectDungeonVariant(3);
                }
            }

            var gamepad = Gamepad.current;
            if (gamepad != null)
            {
                if (gamepad.leftShoulder.wasPressedThisFrame) SelectWeapon(ArenaWeaponKind.Espada);
                if (gamepad.rightShoulder.wasPressedThisFrame) SelectWeapon(ArenaWeaponKind.Pistola);
            }
        }

        void SelectWeapon(ArenaWeaponKind kind)
        {
            if (CaosLoadout.StartingWeapon == kind) return;
            CaosLoadout.StartingWeapon = kind;
            Debug.Log($"[Caos] Arma inicial elegida en la sala: {kind}");
        }

        void SelectDungeonVariant(int id)
        {
            if (CaosSession.DungeonVariant == id) return;
            CaosSession.DungeonVariant = id;
            Debug.Log($"[Caos] Mazmorra elegida en la sala: {DungeonVariants.Get(id).Name}");
        }

        void OnMessage(CaosMessageKind kind, string payload, string from)
        {
            switch (kind)
            {
                case CaosMessageKind.Hello:
                    if (_peer.IsHost && _peer.PeerNames.Count > 0)
                    {
                        _peer.Broadcast(CaosMessageKind.PeerJoined, payload);
                        Debug.Log($"[Caos] Jugador unido: {payload}");
                        if (_autoStart) StartMission();
                        if (_autoDungeon) StartDungeon();
                    }
                    break;
                case CaosMessageKind.PeerJoined:
                    _chat.Add($"→ {payload} se unió a la sala");
                    TrimChat();
                    break;
                case CaosMessageKind.PeerLeft:
                    _chat.Add($"← {payload} salió de la sala");
                    TrimChat();
                    break;
                case CaosMessageKind.Chat:
                    _chat.Add($"{from}: {payload}");
                    TrimChat();
                    break;
                case CaosMessageKind.Start:
                    if (_peer.IsClient && !_started)
                    {
                        _started = true;
                        CaosSession.Prepare(false, _name);
                        LoadScene(MissionSceneName, "Preparando la misión...",
                            "Generando el caos...", CaosFrontendArt.Slot.Arena);
                    }
                    break;
                case CaosMessageKind.DungeonStart:
                    if (_peer.IsClient && !_started)
                    {
                        _started = true;
                        string[] fields = CaosNetMessages.Split(payload);
                        string playerName = fields.Length > 1 ? fields[1] : _name;
                        if (fields.Length > 0 && int.TryParse(fields[0], out int seed))
                            CaosSession.DungeonSeed = seed;
                        CaosSession.Prepare(false, playerName);
                        LoadScene(DungeonSceneName, "Preparando la mazmorra...",
                            "Generando el caos...", CaosFrontendArt.Slot.Dungeon);
                    }
                    break;
            }
        }

        void TrimChat()
        {
            while (_chat.Count > 6) _chat.RemoveAt(0);
        }

        void CreateRoom()
        {
            if (_peer.StartHost(out string error))
            {
                _peer.DisplayName = _name;
                _outsidePortText = _peer.Port.ToString();
                _status = "Sala creada. Preparando y copiando los datos para Internet…";
                _chat.Add("Sala creada. Esperando invitados…");
                Debug.Log($"[Caos] Código de sala: {CaosRoomCode.Build(CaosRoomCode.LocalAddress(), _peer.Port)}");
                StartCoroutine(FetchPublicIp());
            }
            else
            {
                _status = error;
            }
        }

        void Join(string host, int port)
        {
            if (_peer.Connect(host, port, out string error))
            {
                _status = $"Conectado a la sala de {host}:{port}.";
                _chat.Add("Conectado. Esperando al anfitrión…");
                Debug.Log($"[Caos] Conectado a {host}:{port}");
            }
            else
            {
                _status = $"No se pudo entrar en {host}:{port}. {error}";
                Debug.LogWarning($"[Caos] Fallo al unirse a {host}:{port}: {error}");
            }
        }

        IEnumerator FetchPublicIp()
        {
            if (_fetchingPublicIp) yield break;
            _fetchingPublicIp = true;
            _publicStatus = "Consultando IP pública…";

            using (var request = UnityWebRequest.Get("https://api.ipify.org?format=text"))
            {
                request.timeout = 8;
                var operation = request.SendWebRequest();
                while (!operation.isDone) yield return null;

                if (request.result == UnityWebRequest.Result.Success &&
                    IPAddress.TryParse(request.downloadHandler.text.Trim(), out var address) &&
                    address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    _publicIp = address.ToString();
                    _publicStatus = "IP pública lista y copiada.";
                    CopyInternetEndpoint();
                    Debug.Log($"[Caos] Datos para Internet copiados al crear sala: {InternetEndpoint()}");
                }
                else
                {
                    _publicStatus = "No se pudo consultar la IP pública.";
                    _status = "Sala creada. Escribe tu IP pública:PUERTO en el campo INTERNET.";
                }
            }

            _fetchingPublicIp = false;
        }

        int OutsidePort()
        {
            return int.TryParse(_outsidePortText, out int value) && value >= 1 && value <= 65535
                ? value
                : _peer != null ? _peer.Port : 7777;
        }

        string InternetEndpoint()
        {
            string ip = string.IsNullOrEmpty(_publicIp) ? "<IP pública>" : _publicIp;
            return ip + ":" + OutsidePort();
        }

        void CopyInternetEndpoint()
        {
            // Solo el endpoint: el amigo puede pegarlo directamente en UNIRSE.
            GUIUtility.systemCopyBuffer = InternetEndpoint();
            _status = $"Copiado {InternetEndpoint()}. Abre TCP {OutsidePort()} en tu router.";
        }

        void StartMission()
        {
            if (!_peer.IsHost) return;
            _started = true;
            CaosSession.Prepare(true, _name);
            _peer.Broadcast(CaosMessageKind.Start, _name);
            LoadScene(MissionSceneName, "Preparando la misión...",
                "Generando el caos...", CaosFrontendArt.Slot.Arena);
        }

        void StartDungeon()
        {
            if (!_peer.IsHost) return;
            _started = true;
            // La variante viaja dentro de la semilla: el mensaje DungeonStart
            // sigue llevando los mismos dos campos (semilla y nombre).
            int seed = DungeonVariants.Pack(CaosSession.DungeonVariant,
                System.Environment.TickCount);
            CaosSession.Prepare(true, _name);
            CaosSession.DungeonSeed = seed;
            Debug.Log($"[Caos] Iniciando {DungeonVariants.Get(CaosSession.DungeonVariant).Name} " +
                $"con semilla empaquetada {seed}");
            _peer.Broadcast(CaosMessageKind.DungeonStart,
                CaosNetMessages.Join(seed.ToString(), _name));
            LoadScene(DungeonSceneName, "Preparando la mazmorra...",
                "Generando el caos...", CaosFrontendArt.Slot.Dungeon);
        }

        void LoadScene(string sceneName, string subtitle, string detail,
            CaosFrontendArt.Slot slot)
        {
            CaosSceneLoader.Begin(sceneName, "ARENA CAOS", subtitle, detail,
                CaosFrontendArt.Get(slot));
        }

        void OnGUI()
        {
            if (CaosSceneLoader.IsLoading) return;

            EnsureStyles();

            float width = Mathf.Min(700f, Screen.width - 40f);
            float x = (Screen.width - width) * 0.5f;
            float y = 40f;

            GUI.Label(new Rect(x, y, width, 46f), "LOBBY CAOS · SALA PRIVADA", _titleStyle);
            y += 58f;

            GUI.Label(new Rect(x, y, 120f, 30f), "NOMBRE", _labelStyle);
            string newName = GUI.TextField(new Rect(x + 120f, y, 220f, 32f), _name, 16);
            if (newName != _name)
            {
                _name = newName;
                _peer.DisplayName = _name;
            }

            string role = _peer.IsHost ? "ANFITRIÓN" : (_peer.IsClient ? "INVITADO" : "SIN SALA");
            GUI.Label(new Rect(x + 370f, y, width - 370f, 32f), $"ESTADO: {role}", _labelStyle);
            y += 44f;

            // Esta sala es la que usan -host y -code, así que la elección también
            // vive aquí y no solo en el lobby visual del menú principal.
            bool sword = CaosLoadout.StartingWeapon == ArenaWeaponKind.Espada;
            GUI.Label(new Rect(x, y, 120f, 32f), "ARMA INICIAL", _labelStyle);
            if (GUI.Button(new Rect(x + 120f, y, 160f, 32f),
                    sword ? "▶ ESPADA RAYO" : "ESPADA RAYO", _buttonStyle))
                SelectWeapon(ArenaWeaponKind.Espada);
            if (GUI.Button(new Rect(x + 288f, y, 160f, 32f),
                    sword ? "PISTOLA" : "▶ PISTOLA", _buttonStyle))
                SelectWeapon(ArenaWeaponKind.Pistola);
            GUI.Label(new Rect(x + 456f, y, width - 456f, 32f), "Z / X", _smallStyle);
            y += 40f;

            // La mazmorra también se elige aquí para las partidas con amigos.
            GUI.Label(new Rect(x, y, 100f, 32f), "MAZMORRA", _labelStyle);
            bool enabledBefore = GUI.enabled;
            GUI.enabled = _peer.IsHost;
            for (int i = 0; i < DungeonVariants.Count; i++)
            {
                string label = CaosSession.DungeonVariant == i
                    ? "▶ " + DungeonVariants.All[i].ShortName
                    : DungeonVariants.All[i].ShortName;
                if (GUI.Button(new Rect(x + 104f + i * 134f, y, 130f, 32f),
                        label, _buttonStyle))
                    SelectDungeonVariant(i);
            }
            GUI.enabled = enabledBefore;
            GUI.Label(new Rect(x + 644f, y, 56f, 32f), "1-4", _smallStyle);
            y += 44f;

            if (GUI.Button(new Rect(x, y, 200f, 42f), "CREAR SALA", _buttonStyle)) CreateRoom();

            if (_peer.IsHost)
            {
                string code = CaosRoomCode.Build(CaosRoomCode.LocalAddress(), _peer.Port);
                GUI.Label(new Rect(x + 210f, y - 4f, 150f, 26f), "CÓDIGO DE SALA", _labelStyle);
                GUI.Label(new Rect(x + 210f, y + 18f, 260f, 30f), code, _titleStyle);
                if (GUI.Button(new Rect(x + width - 160f, y, 160f, 42f), "COPIAR CÓDIGO"))
                {
                    GUIUtility.systemCopyBuffer = code;
                    _status = "Código copiado. Envíalo a tu amigo por chat.";
                }
            }
            else
            {
                _joinText = GUI.TextField(new Rect(x + 210f, y, width - 410f, 42f), _joinText);
                if (GUI.Button(new Rect(x + width - 190f, y, 190f, 42f), "UNIRSE"))
                {
                    if (CaosRoomCode.TryParse(_joinText, out string host, out int port)) Join(host, port);
                    else _status = "Dato no válido. Usa CAOS-XXXXXXXXXX, IP:PUERTO o DDNS:PUERTO (ej. 192.168.1.5:7777).";
                }
            }
            y += 54f;

            GUI.Label(new Rect(x, y, width, 44f), _status, _labelStyle);
            y += 48f;

            if (_peer.IsHost)
            {
                var addresses = CaosRoomCode.LocalAddresses();
                string list = string.Empty;
                for (int i = 0; i < addresses.Count; i++)
                {
                    if (i > 0) list += " · ";
                    list += addresses[i] + ":" + _peer.Port;
                }

                GUI.Label(new Rect(x, y, width, 34f), $"IP LAN: {list}", _smallStyle);
                y += 32f;

                GUI.Label(new Rect(x, y, width, 34f),
                    $"INTERNET: {InternetEndpoint()} · {_publicStatus}", _smallStyle);
                y += 34f;

                if (GUI.Button(new Rect(x, y, 150f, 30f), "IP PÚBLICA") &&
                    !_fetchingPublicIp)
                    StartCoroutine(FetchPublicIp());
                GUI.Label(new Rect(x + 158f, y, 80f, 30f), "PUERTO", _labelStyle);
                _outsidePortText = GUI.TextField(new Rect(x + 238f, y, 76f, 30f),
                    _outsidePortText, 5);
                if (GUI.Button(new Rect(x + 324f, y, 180f, 30f), "COPIAR INTERNET"))
                    CopyInternetEndpoint();
                y += 36f;
            }
            else
            {
                GUI.Label(new Rect(x, y, width, 28f),
                    "En Internet usa IP pública:PUERTO o DDNS:PUERTO; el anfitrión debe abrir ese TCP.",
                    _smallStyle);
                y += 30f;
            }

            GUI.Label(new Rect(x, y, width, 28f),
                "Hasta 4 jugadores. En LAN permite Caos.exe en el firewall.",
                _smallStyle);
            y += 30f;

            int partySize = _peer.IsHost ? _peer.PeerNames.Count + 1 : (_peer.IsClient ? 2 : 1);
            GUI.Label(new Rect(x, y, width, 28f),
                $"JUGADORES EN LA SALA: {partySize}/4", _labelStyle);
            y += 32f;

            string names = _peer.IsHost
                ? _name + (_peer.PeerNames.Count > 0 ? " · " + string.Join(" · ", _peer.PeerNames) : "")
                : _name + " · Anfitrión";
            GUI.Box(new Rect(x, y, width, 46f), names, _labelStyle);
            y += 58f;

            foreach (string line in _chat)
            {
                GUI.Label(new Rect(x, y, width, 22f), line, _smallStyle);
                y += 22f;
            }
            y += 6f;

            if (_peer.IsHost)
            {
                float third = (width - 8f) / 3f;
                if (GUI.Button(new Rect(x, y, third, 46f), "INICIAR MISIÓN", _buttonStyle))
                    StartMission();
                if (GUI.Button(new Rect(x + third + 4f, y, third, 46f), "INICIAR MAZMORRA", _buttonStyle))
                    StartDungeon();
                if (GUI.Button(new Rect(x + (third + 4f) * 2f, y, third, 46f), "ENVIAR MENSAJE"))
                {
                    if (!string.IsNullOrWhiteSpace(_chatText))
                    {
                        _peer.Broadcast(CaosMessageKind.Chat, _chatText);
                        _chat.Add($"{_name}: {_chatText}");
                        _chatText = string.Empty;
                        TrimChat();
                    }
                }
            }
            else
            {
                _chatText = GUI.TextField(new Rect(x, y, width - 150f, 40f), _chatText);
                if (GUI.Button(new Rect(x + width - 140f, y, 140f, 40f), "ENVIAR") &&
                    !string.IsNullOrWhiteSpace(_chatText))
                {
                    _peer.Send(CaosMessageKind.Chat, _chatText);
                    _chat.Add($"{_name}: {_chatText}");
                    _chatText = string.Empty;
                    TrimChat();
                }
            }
            y += 54f;

            if (GUI.Button(new Rect(x, y, 200f, 38f), "VOLVER AL MENÚ"))
            {
                _peer.Shutdown();
                CaosSession.ResetForMenu();
                SceneManager.LoadScene(MenuSceneName);
            }
        }

        void EnsureStyles()
        {
            if (_titleStyle != null) return;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            };
            _titleStyle.normal.textColor = new Color(1f, 0.85f, 0.35f);

            _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            _labelStyle.normal.textColor = Color.white;

            _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            _smallStyle.normal.textColor = new Color(0.85f, 0.87f, 0.95f);

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 16, fontStyle = FontStyle.Bold,
            };
        }
    }
}
