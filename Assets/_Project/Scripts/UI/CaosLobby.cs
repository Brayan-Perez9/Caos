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

        float _scale = 1f;
        float _offsetX;
        float _offsetY;

        GUIStyle _titleStyle;
        GUIStyle _subtitleStyle;
        GUIStyle _labelStyle;
        GUIStyle _buttonStyle;
        GUIStyle _smallStyle;
        GUIStyle _fieldStyle;
        GUIStyle _panelStyle;
        GUIStyle _kickerStyle;
        GUIStyle _codeStyle;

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

            // Último recurso: si el código es de Internet pero el anfitrión está
            // en este mismo PC (pruebas con dos ventanas), el loopback sí llega.
            if (!connected && CaosRoomCode.IsPublicIPv4(host))
            {
                Debug.Log("[Caos] Probando loopback en este mismo equipo…");
                connected = _peer.Connect("127.0.0.1", port, out error);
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

        /// <summary>Código con la IP de LAN, válido en la misma red.</summary>
        string LanCode()
        {
            int port = _peer != null && _peer.Port > 0 ? _peer.Port : 7777;
            return CaosRoomCode.Build(CaosRoomCode.LocalAddress(), port);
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

            var shell = CaosShellUI.GetStyles();
            EnsureStyles(shell);

            CaosShellUI.ComputeScale(out _scale, out _offsetX, out _offsetY);
            if (_scale <= 0f) return;

            Matrix4x4 previous = CaosShellUI.Begin(_scale, _offsetX, _offsetY);
            try
            {
                var full = new Rect(0f, 0f, CaosShellUI.ReferenceWidth,
                    CaosShellUI.ReferenceHeight);
                CaosShellUI.DrawCover(full,
                    CaosFrontendArt.Get(CaosFrontendArt.Slot.Startup), 0.58f);
                CaosShellUI.DrawRect(full, new Color(0.01f, 0.02f, 0.05f, 0.64f));

                CaosShellUI.DrawShadowLabel(new Rect(80f, 26f, 1200f, 86f),
                    "SALA MULTIJUGADOR", _titleStyle, new Color(0f, 0f, 0f, 0.80f));
                GUI.Label(new Rect(86f, 112f, 1200f, 38f),
                    "INVITA A TU AMIGO Y ELIGE EL CAOS", _subtitleStyle);
                CaosShellUI.DrawRect(new Rect(88f, 154f, 430f, 4f),
                    CaosShellUI.Cyan);
                GUI.Label(new Rect(88f, 166f, 1400f, 26f),
                    "Hasta 4 jugadores · el anfitrión elige la mazmorra y arranca la partida.",
                    _smallStyle);

                DrawRoomPanel();
                DrawStartPanel();
            }
            finally
            {
                CaosShellUI.Restore(previous);
            }
        }

        void DrawRoomPanel()
        {
            var panel = new Rect(80f, 214f, 880f, 800f);
            DrawPanel(panel, CaosShellUI.Cyan, _panelStyle);
            GUI.Label(new Rect(108f, 234f, 400f, 26f), "TU SALA", _kickerStyle);

            GUI.Label(new Rect(108f, 278f, 120f, 32f), "NOMBRE", _labelStyle);
            string newName = GUI.TextField(new Rect(230f, 274f, 300f, 40f),
                _name, 16, _fieldStyle);
            if (newName != _name)
            {
                _name = newName;
                if (_peer != null) _peer.DisplayName = _name;
            }

            string role = _peer != null && _peer.IsHost
                ? "ANFITRIÓN"
                : (_peer != null && _peer.IsClient ? "INVITADO" : "SIN SALA");
            GUI.Label(new Rect(570f, 278f, 360f, 32f),
                $"ESTADO: {role}", _labelStyle);

            // Esta sala es la que usan -host y -code, así que la elección también
            // vive aquí y no solo en el lobby visual del menú principal.
            bool sword = CaosLoadout.StartingWeapon == ArenaWeaponKind.Espada;
            GUI.Label(new Rect(108f, 334f, 150f, 32f), "ARMA INICIAL", _labelStyle);
            if (GUI.Button(new Rect(260f, 330f, 210f, 40f),
                    sword ? "▶ ESPADA RAYO" : "ESPADA RAYO", _buttonStyle))
                SelectWeapon(ArenaWeaponKind.Espada);
            if (GUI.Button(new Rect(480f, 330f, 210f, 40f),
                    sword ? "PISTOLA" : "▶ PISTOLA", _buttonStyle))
                SelectWeapon(ArenaWeaponKind.Pistola);

            // La mazmorra también se elige aquí para las partidas con amigos.
            GUI.Label(new Rect(108f, 390f, 120f, 32f), "MAZMORRA", _labelStyle);
            bool enabledBefore = GUI.enabled;
            GUI.enabled = _peer != null && _peer.IsHost;
            for (int i = 0; i < DungeonVariants.Count; i++)
            {
                string label = CaosSession.DungeonVariant == i
                    ? "▶ " + DungeonVariants.All[i].ShortName
                    : DungeonVariants.All[i].ShortName;
                if (GUI.Button(new Rect(230f + i * 152f, 386f, 144f, 40f),
                        label, _buttonStyle))
                    SelectDungeonVariant(i);
            }
            GUI.enabled = enabledBefore;

            bool host = _peer != null && _peer.IsHost;
            GUI.Label(new Rect(336f, 436f, 400f, 22f),
                host ? "CÓDIGO DE SALA" : "CÓDIGO O IP:PUERTO", _kickerStyle);

            if (GUI.Button(new Rect(108f, 460f, 210f, 44f), "CREAR SALA", _buttonStyle))
                CreateRoom();

            if (host)
            {
                string code = string.IsNullOrEmpty(_roomCode)
                    ? CaosRoomCode.Build(CaosRoomCode.LocalAddress(), _peer.Port)
                    : _roomCode;
                GUI.Label(new Rect(336f, 462f, 420f, 40f), code, _codeStyle);
                if (GUI.Button(new Rect(770f, 460f, 170f, 44f), "COPIAR", _buttonStyle))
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
                _joinText = GUI.TextField(new Rect(336f, 460f, 420f, 44f),
                    _joinText, 64, _fieldStyle);
                if (GUI.Button(new Rect(770f, 460f, 170f, 44f), "UNIRSE", _buttonStyle))
                {
                    if (CaosRoomCode.TryParse(_joinText, out string hostAddress, out int port))
                        Join(hostAddress, port);
                    else
                        _status = "Dato no válido. Pega el código CAOS-XXXXXXXXXX que te envió el anfitrión.";
                }
            }

            GUI.Label(new Rect(108f, 512f, 820f, 56f), _status, _labelStyle);

            if (host)
            {
                string lanCode = LanCode();
                GUI.Label(new Rect(108f, 572f, 820f, 26f),
                    $"SALA EN INTERNET: {InternetEndpoint()} · {_publicStatus}",
                    _smallStyle);

                // Si el código principal es de Internet, mostramos también el
                // de LAN: en la misma red el router no siempre permite volver
                // a entrar por su IP pública (loopback) y daría tiempo de espera.
                if (lanCode != _roomCode)
                {
                    GUI.Label(new Rect(108f, 600f, 630f, 28f),
                        $"CÓDIGO LAN (misma red): {lanCode}",
                        _smallStyle);
                    if (GUI.Button(new Rect(746f, 598f, 194f, 32f),
                            "COPIAR LAN", _buttonStyle))
                    {
                        GUIUtility.systemCopyBuffer = lanCode;
                        _status = "Código LAN copiado. Úsalo si los dos estáis en la misma red.";
                    }
                }

                if (GUI.Button(new Rect(108f, 640f, 220f, 34f),
                        "REPREPARAR CÓDIGO", _buttonStyle) &&
                    !_preparingInternet && !_peer.IsClient)
                    StartCoroutine(PrepareInternetRoom());
            }
            else
            {
                GUI.Label(new Rect(108f, 590f, 820f, 28f),
                    "Pega solo el código que te envíe el anfitrión y pulsa UNIRSE.",
                    _smallStyle);
            }

            int partySize = _peer != null && _peer.IsHost
                ? _peer.PeerNames.Count + 1
                : (_peer != null && _peer.IsClient ? 2 : 1);
            GUI.Label(new Rect(108f, 682f, 820f, 28f),
                $"JUGADORES EN LA SALA: {partySize}/4", _labelStyle);

            string names = _peer != null && _peer.IsHost
                ? _name + (_peer.PeerNames.Count > 0
                    ? " · " + string.Join(" · ", _peer.PeerNames)
                    : string.Empty)
                : _name + " · Anfitrión";
            var namesBox = new Rect(108f, 712f, 820f, 44f);
            CaosShellUI.DrawRect(namesBox, new Color(0.02f, 0.05f, 0.09f, 0.82f));
            CaosShellUI.DrawOutline(namesBox, CaosShellUI.Cyan, 1f);
            GUI.Label(new Rect(namesBox.x + 12f, namesBox.y + 6f,
                namesBox.width - 24f, namesBox.height - 12f), names, _labelStyle);

            float chatY = 772f;
            foreach (string line in _chat)
            {
                GUI.Label(new Rect(108f, chatY, 820f, 22f), line, _smallStyle);
                chatY += 24f;
            }

            if (GUI.Button(new Rect(108f, 920f, 240f, 44f),
                    "VOLVER AL MENÚ", _buttonStyle))
                BackToMenu();
        }

        void DrawStartPanel()
        {
            var panel = new Rect(1000f, 214f, 840f, 800f);
            DrawPanel(panel, CaosShellUI.Coral, _panelStyle);
            GUI.Label(new Rect(1028f, 234f, 500f, 26f), "INICIAR PARTIDA",
                _kickerStyle);

            bool host = _peer != null && _peer.IsHost;
            bool enabledBefore = GUI.enabled;
            GUI.enabled = host;
            if (GUI.Button(new Rect(1028f, 278f, 784f, 64f),
                    "INICIAR MISIÓN", _buttonStyle))
                StartMission();
            if (GUI.Button(new Rect(1028f, 358f, 784f, 64f),
                    "INICIAR MAZMORRA", _buttonStyle))
                StartDungeon();
            GUI.enabled = enabledBefore;
            if (!host)
                GUI.Label(new Rect(1028f, 430f, 784f, 24f),
                    "Solo el anfitrión puede iniciar la partida.", _smallStyle);

            GUI.Label(new Rect(1028f, 474f, 500f, 22f), "CHAT DE LA SALA",
                _kickerStyle);
            _chatText = GUI.TextField(new Rect(1028f, 500f, 600f, 44f),
                _chatText, 120, _fieldStyle);
            if (GUI.Button(new Rect(1640f, 500f, 172f, 44f), "ENVIAR",
                    _buttonStyle))
                SendChat();

            GUI.Label(new Rect(1028f, 566f, 784f, 24f),
                "Hasta 4 jugadores. En LAN permite Caos.exe en el firewall.",
                _smallStyle);

            GUI.Label(new Rect(1028f, 618f, 500f, 22f), "CÓMO CONECTAR",
                _kickerStyle);
            GUI.Label(new Rect(1028f, 646f, 784f, 130f),
                "1. Pulsa CREAR SALA y copia el código.\n" +
                "2. Envíalo a tu amigo por chat o Discord.\n" +
                "3. Tu amigo pega el código y pulsa UNIRSE.\n" +
                "4. Cuando esté dentro, inicia la misión o la mazmorra.",
                _smallStyle);

            var tip = new Rect(1028f, 790f, 784f, 110f);
            CaosShellUI.DrawRect(tip, new Color(0.02f, 0.05f, 0.09f, 0.82f));
            CaosShellUI.DrawOutline(tip, CaosShellUI.Cyan, 2f);
            GUI.Label(new Rect(tip.x + 16f, tip.y + 12f, tip.width - 32f, 24f),
                "CONSEJO", _kickerStyle);
            GUI.Label(new Rect(tip.x + 16f, tip.y + 40f, tip.width - 32f, 60f),
                "Misma red (casa): usa el CÓDIGO LAN. Redes distintas: usa el código " +
                "de Internet. Si tu router no permite volver a su IP pública, el de " +
                "Internet fallará aunque los dos estéis en la misma casa.",
                _smallStyle);

            if (GUI.Button(new Rect(1028f, 920f, 300f, 44f),
                    "VOLVER AL MENÚ", _buttonStyle))
                BackToMenu();
        }

        void SendChat()
        {
            if (_peer == null || string.IsNullOrWhiteSpace(_chatText)) return;
            if (!_peer.IsHost && !_peer.IsClient)
            {
                _status = "Crea una sala o únete antes de enviar mensajes.";
                return;
            }

            if (_peer.IsHost)
                _peer.Broadcast(CaosMessageKind.Chat, _chatText);
            else
                _peer.Send(CaosMessageKind.Chat, _chatText);

            _chat.Add($"{_name}: {_chatText}");
            _chatText = string.Empty;
            TrimChat();
        }

        void BackToMenu()
        {
            if (_peer != null) _peer.Shutdown();
            CaosSession.ResetForMenu();
            SceneManager.LoadScene(MenuSceneName);
        }

        void DrawPanel(Rect rect, Color outline, GUIStyle style)
        {
            CaosShellUI.DrawRect(new Rect(rect.x + 8f, rect.y + 10f,
                rect.width, rect.height), new Color(0f, 0f, 0f, 0.40f));
            GUI.Box(rect, GUIContent.none, style);
            CaosShellUI.DrawOutline(rect, outline, 2f);
        }

        void EnsureStyles(CaosShellUI.Styles shell)
        {
            if (_titleStyle != null) return;

            _titleStyle = new GUIStyle(shell.Title) { fontSize = 64 };
            _titleStyle.normal = new GUIStyleState { textColor = CaosShellUI.Gold };

            _subtitleStyle = new GUIStyle(shell.Subtitle) { fontSize = 26 };
            _subtitleStyle.normal = new GUIStyleState { textColor = CaosShellUI.Cyan };

            _labelStyle = new GUIStyle(shell.Section)
            {
                fontSize = 18,
                wordWrap = true
            };
            _labelStyle.normal = new GUIStyleState { textColor = Color.white };

            _smallStyle = new GUIStyle(shell.Hint) { fontSize = 16 };
            _smallStyle.normal = new GUIStyleState
            {
                textColor = new Color(0.78f, 0.86f, 0.96f, 0.90f)
            };

            _buttonStyle = new GUIStyle(shell.Button);
            _fieldStyle = new GUIStyle(shell.Field);
            _panelStyle = new GUIStyle(shell.Panel);
            _kickerStyle = new GUIStyle(shell.Kicker);

            _codeStyle = new GUIStyle(shell.Section) { fontSize = 26 };
            _codeStyle.normal = new GUIStyleState { textColor = CaosShellUI.Gold };
        }
    }
}
