using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Caos.Dungeon;
using Caos.Maps;
using Caos.Net;
using Caos.Player;

namespace Caos.UI
{
    /// <summary>
    /// Lobby de la sala: CREAR SALA abre el puerto por UPnP y genera un código
    /// CAOS-XXXXXXXXXX con la IP pública, que se copia solo. El invitado pega
    /// ese código y pulsa UNIRSE. Sin UPnP se usa el código de LAN.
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
        string _roomCode = string.Empty;
        string _publicIp = string.Empty;
        string _publicStatus = "IP pública: no consultada.";
        int _outsidePort = 7777;
        bool _preparingInternet;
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
                string raw = string.Empty;
                foreach (string argument in args)
                {
                    if (argument != null &&
                        argument.StartsWith("-code=", StringComparison.OrdinalIgnoreCase))
                        raw = argument.Substring(6);
                }
                _joinText = string.IsNullOrEmpty(raw) ? CaosRoomCode.Build(host, port) : raw;
                Join(host, port);
            }
        }

        void OnDestroy()
        {
            // El peer persiste entre escenas: él libera el reenvío UPnP al
            // cerrar la sala o la aplicación, no al cambiar de escena.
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
            if (_peer.IsHost)
            {
                _status = "Ya hay una sala creada. Envía el código a tu amigo.";
                return;
            }

            if (_peer.StartHost(out string error))
            {
                _peer.DisplayName = _name;
                _outsidePort = _peer.Port;
                _roomCode = CaosRoomCode.Build(CaosRoomCode.LocalAddress(), _peer.Port);
                _status = "Sala creada. Preparando código para Internet…";
                _chat.Add("Sala creada. Esperando invitados…");
                Debug.Log($"[Caos] Código inicial (LAN): {_roomCode}");
                StartCoroutine(PrepareInternetRoom());
            }
            else
            {
                _status = error;
            }
        }

        void Join(string host, int port)
        {
            _status = $"Conectando con {host}:{port}…";
            bool connected = _peer.Connect(host, port, out string error);

            // En Internet el primer SYN a veces se pierde; repetimos una vez
            // antes de dar el error definitivo.
            if (!connected)
            {
                Debug.Log("[Caos] Primer intento fallido; reintentando…");
                connected = _peer.Connect(host, port, out error);
            }

            if (connected)
            {
                _status = $"Conectado a la sala de {host}:{port}.";
                _chat.Add("Conectado. Esperando al anfitrión…");
                Debug.Log($"[Caos] Conectado a {host}:{port}");
            }
            else
            {
                _status = $"No se pudo entrar en {host}:{port}. {error}";
                if (!CaosRoomCode.IsPublicIPv4(host))
                    _status += " Ese código es de LAN; pide a tu amigo el código de Internet.";
                Debug.LogWarning($"[Caos] Fallo al unirse a {host}:{port}: {error}");
            }
        }

        /// <summary>
        /// Abre el puerto por UPnP, consulta la IP pública y deja en el
        /// portapapeles un código CAOS-... que funciona fuera de la LAN.
        /// </summary>
        IEnumerator PrepareInternetRoom()
        {
            if (_preparingInternet || _peer == null || !_peer.IsHost) yield break;
            _preparingInternet = true;
            _publicStatus = "Abriendo puerto y consultando IP pública…";
            _status = "Preparando el código para Internet…";

            int internalPort = _peer.Port;
            var forwarding = Task.Run(() => CaosUpnp.Forward(internalPort));
            var publicIpTask = Task.Run(QueryPublicIp);

            while (!forwarding.IsCompleted || !publicIpTask.IsCompleted)
                yield return null;

            CaosUpnp.Result mapped = forwarding.Result;
            string queriedIp = publicIpTask.Result;

            bool routerReportedIp = !string.IsNullOrEmpty(mapped.RouterExternalIp) &&
                                    mapped.RouterExternalIp != "0.0.0.0";
            bool routerIpPublic = CaosRoomCode.IsPublicIPv4(mapped.RouterExternalIp);
            bool cgnat = mapped.Success && routerReportedIp && !routerIpPublic;
            bool queriedPublic = CaosRoomCode.IsPublicIPv4(queriedIp);
            bool internetReady = false;
            string publicIp = string.Empty;

            if (cgnat)
            {
                _publicStatus = "CGNAT detectado: el router abrió el puerto, pero su IP es privada.";
                _status = "Código de LAN copiado. Tu operadora usa CGNAT; haría falta un relay.";
                _chat.Add("CGNAT detectado: este código no sirve desde Internet.");
            }
            else if (mapped.Success && routerIpPublic)
            {
                publicIp = mapped.RouterExternalIp;
                internetReady = true;
            }
            else if (queriedPublic)
            {
                publicIp = queriedIp;
                internetReady = mapped.Success;
            }
            else
            {
                _publicStatus = mapped.Success
                    ? "Puerto abierto, pero sin IP pública consultable."
                    : $"Puerto sin abrir: {mapped.Error}";
            }

            if (!string.IsNullOrEmpty(publicIp))
            {
                _publicIp = publicIp;
                _outsidePort = mapped.Success ? mapped.ExternalPort : internalPort;
                _roomCode = CaosRoomCode.Build(publicIp, _outsidePort);

                if (internetReady)
                {
                    _publicStatus = $"Internet listo ({InternetEndpoint()}, puerto abierto por el router).";
                    _status = $"Código copiado: {_roomCode}. Envíalo a tu amigo.";
                }
                else
                {
                    _publicStatus = $"IP pública {publicIp}, pero el router no confirmó el puerto.";
                    _status = $"Código copiado: {_roomCode}. Puede fallar si el puerto está cerrado.";
                }
            }
            else
            {
                _publicIp = string.Empty;
                _outsidePort = internalPort;
                _roomCode = CaosRoomCode.Build(CaosRoomCode.LocalAddress(), internalPort);
                _status = $"Código de LAN copiado: {_roomCode}.";
            }

            GUIUtility.systemCopyBuffer = _roomCode;
            _chat.Add("Código listo y copiado al portapapeles.");
            Debug.Log($"[Caos] Código de sala listo: {_roomCode} → {InternetEndpoint()} " +
                      $"(puerto abierto={mapped.Success}, CGNAT={cgnat})");
            _preparingInternet = false;
        }

        static string QueryPublicIp()
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create("https://api.ipify.org?format=text");
                request.Timeout = 5000;
                request.ReadWriteTimeout = 5000;

                using (var response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    string text = reader.ReadToEnd().Trim();
                    return IPAddress.TryParse(text, out var address) &&
                           address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                        ? address.ToString()
                        : string.Empty;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        string InternetEndpoint()
        {
            string ip = string.IsNullOrEmpty(_publicIp) ? "<IP pública>" : _publicIp;
            return ip + ":" + _outsidePort;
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
                string code = string.IsNullOrEmpty(_roomCode)
                    ? CaosRoomCode.Build(CaosRoomCode.LocalAddress(), _peer.Port)
                    : _roomCode;
                GUI.Label(new Rect(x + 210f, y - 4f, 150f, 26f), "CÓDIGO DE SALA", _labelStyle);
                GUI.Label(new Rect(x + 210f, y + 18f, 260f, 30f), code, _titleStyle);
                if (GUI.Button(new Rect(x + width - 160f, y, 160f, 42f), "COPIAR CÓDIGO"))
                {
                    if (_preparingInternet)
                    {
                        _status = "Espera un momento: aún se está preparando el código de Internet.";
                    }
                    else
                    {
                        GUIUtility.systemCopyBuffer = code;
                        _status = "Código copiado. Envíalo a tu amigo por chat.";
                    }
                }
            }
            else
            {
                _joinText = GUI.TextField(new Rect(x + 210f, y, width - 410f, 42f), _joinText);
                if (GUI.Button(new Rect(x + width - 190f, y, 190f, 42f), "UNIRSE"))
                {
                    if (CaosRoomCode.TryParse(_joinText, out string host, out int port)) Join(host, port);
                    else _status = "Dato no válido. Pega el código CAOS-XXXXXXXXXX que te envió el anfitrión.";
                }
            }
            y += 54f;

            GUI.Label(new Rect(x, y, width, 44f), _status, _labelStyle);
            y += 48f;

            if (_peer.IsHost)
            {
                GUI.Label(new Rect(x, y, width, 30f),
                    $"SALA EN INTERNET: {InternetEndpoint()} · {_publicStatus}", _smallStyle);
                y += 30f;
                if (GUI.Button(new Rect(x, y, 190f, 30f), "REPREPARAR CÓDIGO") &&
                    !_preparingInternet && !_peer.IsClient)
                    StartCoroutine(PrepareInternetRoom());
                y += 34f;
            }
            else
            {
                GUI.Label(new Rect(x, y, width, 28f),
                    "Pega solo el código que te envíe el anfitrión y pulsa UNIRSE.", _smallStyle);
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
