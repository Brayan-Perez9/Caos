using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Caos.Maps;
using Caos.Net;
using Caos.Player;

namespace Caos.Dungeon
{
    /// <summary>
    /// Traduce las llamadas de combate de los monstruos/jefes de Arena al director
    /// de la mazmorra. Así reutilizamos ArenaMonster, ArenaBoss y los proyectiles
    /// sin duplicar su lógica ni depender de ArenaDirector.
    /// </summary>
    public class DungeonCombatBridge : MonoBehaviour, IArenaCombatDirector
    {
        static readonly Color BloodColor = new Color(0.58f, 0.02f, 0.03f);
        const float ReloadSeconds = 0.72f;
        static readonly Dictionary<ArenaElement, Material> BulletMaterials =
            new Dictionary<ArenaElement, Material>();
        static readonly Dictionary<Color, Material> EnemyBulletMaterials =
            new Dictionary<Color, Material>();

        [SerializeField] ArenaWeaponKind weapon = ArenaWeaponKind.Pistola;
        [SerializeField] ArenaElement element = ArenaElement.Normal;
        [SerializeField] float weaponDamage = 24f;
        [SerializeField] float fireInterval = 0.24f;

        DungeonDirector _director;
        DungeonVariantProfile Profile => _director != null
            ? _director.Variant : DungeonVariants.Get(DungeonVariants.Classic);
        PlayerController _player;
        ChaosHealth _health;
        DungeonRunState _state;
        CaosNetPlayers _netPlayers;

        CaosNetPlayers NetPlayers => _netPlayers != null
            ? _netPlayers
            : _netPlayers = FindFirstObjectByType<CaosNetPlayers>();

        readonly List<GameObject> _spawned = new List<GameObject>();
        readonly List<ArenaMonster> _monsters = new List<ArenaMonster>();
        readonly List<ArenaBoss> _bosses = new List<ArenaBoss>();

        float _nextFire;
        float _nextTrapHit;
        int _ammo;
        bool _reloading;
        bool _reloadLogged;
        bool _bulletLogged;
        float _reloadUntil;

        public bool CanFire => _director != null && !_director.Finished &&
            !_director.TransitionActive && _player != null && _player.InputEnabled;

        public bool UpgradePending => false;

        public Vector3 ClampWorldPosition(Vector3 point) =>
            _director != null ? _director.ClampToRoom(point) : point;

        public ArenaElement Element => _state != null && _state.BurnOnHit &&
            element == ArenaElement.Normal ? ArenaElement.Fuego : element;

        public Color ElementColor => ArenaElementInfo.Color(Element);

        public int ActiveEnemyCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _monsters.Count; i++)
                    if (_monsters[i] != null && !_monsters[i].IsDead) count++;
                for (int i = 0; i < _bosses.Count; i++)
                    if (_bosses[i] != null && !_bosses[i].IsDead) count++;
                return count;
            }
        }

        public bool BossAlive
        {
            get
            {
                for (int i = 0; i < _bosses.Count; i++)
                    if (_bosses[i] != null && !_bosses[i].IsDead) return true;
                return false;
            }
        }

        public float BossHealth01
        {
            get
            {
                for (int i = 0; i < _bosses.Count; i++)
                {
                    if (_bosses[i] == null || _bosses[i].IsDead) continue;
                    ChaosHealth health = _bosses[i].GetComponent<ChaosHealth>();
                    return health != null && health.Max > 0f
                        ? Mathf.Clamp01(health.Current / health.Max) : 1f;
                }
                return 0f;
            }
        }

        public Vector3 BossPosition
        {
            get
            {
                for (int i = 0; i < _bosses.Count; i++)
                    if (_bosses[i] != null && !_bosses[i].IsDead)
                        return _bosses[i].transform.position;
                return transform.position;
            }
        }

        void Start()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-sword") >= 0)
            {
                weapon = ArenaWeaponKind.Espada;
                element = ArenaElement.Rayo;
                Debug.Log("[Caos] Espada eléctrica en mazmorra (-sword)");
            }
            else if (System.Array.IndexOf(args, "-pistol") >= 0)
            {
                weapon = ArenaWeaponKind.Pistola;
                element = ArenaElement.Normal;
            }
            else
            {
                weapon = CaosLoadout.StartingWeapon;
                element = CaosLoadout.StartingElement;
            }
            _ammo = Magazine();
            _reloading = false;
            CharacterCustomization.Instance?.SetWeaponVisible(weapon, element);
        }

        void Update()
        {
            if (_reloading && Time.time >= _reloadUntil)
            {
                _reloading = false;
                _ammo = Magazine();
            }

            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame && CanFire)
                Reload();
        }

        public void Configure(DungeonDirector director, PlayerController player,
            ChaosHealth health, DungeonRunState state)
        {
            _director = director;
            _player = player;
            _health = health;
            _state = state;
        }

        /// <summary>
        /// Cambia de arma al entrar en una sala. La primera respeta la elección
        /// del lobby; las demás siguen equipando la arma propia de cada reto.
        /// </summary>
        public void SetWeapon(ArenaWeaponKind kind, ArenaElement newElement,
            bool useStartLoadout = false)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-sword") >= 0)
            {
                kind = ArenaWeaponKind.Espada;
                newElement = ArenaElement.Rayo;
            }
            else if (System.Array.IndexOf(args, "-pistol") >= 0)
            {
                kind = ArenaWeaponKind.Pistola;
                newElement = ArenaElement.Normal;
            }
            else if (useStartLoadout)
            {
                kind = CaosLoadout.StartingWeapon;
                newElement = CaosLoadout.StartingElement;
            }

            weapon = kind;
            element = newElement;
            _nextFire = Time.time + 0.12f;
            _ammo = Magazine();
            _reloading = false;
            CharacterCustomization.Instance?.SetWeaponVisible(kind, newElement);
        }

        /// <summary>Arma realmente equipada, para que el HUD no muestre la de la sala.</summary>
        public ArenaWeaponKind Weapon => weapon;

        public int Ammo => _ammo;
        public int MagazineSize => Magazine();
        public bool Reloading => _reloading;
        public float ReloadProgress => _reloading
            ? Mathf.Clamp01(1f - (_reloadUntil - Time.time) / ReloadSeconds) : 0f;

        bool IArenaCombatDirector.Finished => _director != null && _director.Finished;

        /// <summary>El puente expone la racha de bajas del director de mazmorra.</summary>
        int IArenaCombatDirector.LocalKills => _director != null ? _director.LocalKills : 0;

        // ------------------------------------------------------------ dispara

        public void TryFire(Transform shooter, Vector3 aimPoint)
        {
            if (!CanFire) return;

            // Con espada el clic es un golpe: nunca se generan balas.
            if (weapon == ArenaWeaponKind.Espada)
            {
                TryMelee(shooter, aimPoint);
                return;
            }

            if (Time.time < _nextFire) return;
            if (_reloading) return;
            if (_ammo <= 0)
            {
                Reload();
                return;
            }
            _ammo--;

            float interval = fireInterval;
            if (element == ArenaElement.Aire) interval *= 0.82f;
            _nextFire = Time.time + interval;

            Vector3 origin = shooter.position + Vector3.up * 0.95f + shooter.forward * 0.45f;
            Vector3 direction = aimPoint - origin;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) direction = shooter.forward;
            direction.Normalize();

            float speed = weapon == ArenaWeaponKind.Rifle ? 44f
                : weapon == ArenaWeaponKind.Escopeta ? 31f : 36f;
            float spread = weapon == ArenaWeaponKind.Escopeta ? 11f
                : weapon == ArenaWeaponKind.Rifle ? 2.5f : 0f;
            float damage = weaponDamage * (_state != null ? _state.DamageMultiplier : 1f);
            if (weapon == ArenaWeaponKind.Escopeta) damage /= 1.8f;
            int pellets = weapon == ArenaWeaponKind.Escopeta ? 4 : 1;

            for (int i = 0; i < pellets; i++)
            {
                Vector3 shotDirection = direction;
                if (spread > 0f)
                {
                    float yaw = Random.Range(-spread, spread);
                    shotDirection = Quaternion.Euler(0f, yaw, 0f) * direction;
                }
                SpawnBullet(origin, shotDirection, speed, damage, Element);
            }

            ArenaAudio.Play(ArenaAudio.Sound.Shoot, origin, weapon == ArenaWeaponKind.Escopeta ? 0.6f : 0.4f);
            CharacterCustomization.Instance?.NotifyShot();
            ArenaJuice.Current.AddTrauma(weapon == ArenaWeaponKind.Escopeta ? 0.08f : 0.04f);
        }

        /// <summary>Recarga de la mazmorra: balas contadas y manos en el cargador.</summary>
        void Reload()
        {
            if (weapon == ArenaWeaponKind.Espada || _reloading || _ammo >= Magazine()) return;

            _reloading = true;
            _reloadUntil = Time.time + ReloadSeconds;
            Vector3 at = _player != null
                ? _player.transform.position + Vector3.up * 1.2f
                : transform.position;

            CharacterCustomization.Instance?.NotifyReload();
            ArenaAudio.Play(ArenaAudio.Sound.Upgrade, at, 0.35f);
            ChaosFx.Burst(at, ElementColor, 8);
            ArenaJuice.Current.Pickup(at);

            if (!_reloadLogged)
            {
                Debug.Log($"[Caos] Recarga en mazmorra de {weapon}: {_ammo}/{Magazine()} balas, " +
                          "dedos flexionados sobre el cargador");
                _reloadLogged = true;
            }
        }

        /// <summary>Cargador de cada arma; la espada no consume balas.</summary>
        int Magazine()
        {
            if (weapon == ArenaWeaponKind.Escopeta) return 6;
            if (weapon == ArenaWeaponKind.Rifle) return 30;
            if (weapon == ArenaWeaponKind.Espada) return 0;
            return 12;
        }

        /// <summary>Golpe eléctrico cuerpo a cuerpo de la espada, sin balas.</summary>
        void TryMelee(Transform shooter, Vector3 aimPoint)
        {
            if (Time.time < _nextFire) return;
            _nextFire = Time.time + Mathf.Max(0.18f,
                weapon == ArenaWeaponKind.Espada ? 0.42f : fireInterval);

            Vector3 origin = shooter.position + Vector3.up * 0.95f;
            Vector3 direction = aimPoint - origin;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) direction = shooter.forward;
            float length = direction.magnitude;
            direction = length > 0.0001f ? direction / length : Vector3.forward;

            float damage = weaponDamage *
                (_state != null ? _state.DamageMultiplier : 1f) * 1.45f;
            const float reach = 2.9f;
            int hits = 0;

            for (int i = 0; i < _monsters.Count; i++)
            {
                ArenaMonster monster = _monsters[i];
                if (monster == null || monster.IsDead) continue;
                Vector3 toTarget = monster.transform.position - shooter.position;
                toTarget.y = 0f;
                float distance = toTarget.magnitude;
                if (distance > reach || distance < 0.001f) continue;
                if (Vector3.Dot(direction, toTarget / distance) < 0.25f) continue;
                monster.TakeDamage(damage, monster.transform.position + Vector3.up * 0.8f,
                    direction, ArenaElement.Rayo, false);
                ((IArenaCombatDirector)this).ReportDamageDealt(damage);
                hits++;
            }

            for (int i = 0; i < _bosses.Count; i++)
            {
                ArenaBoss boss = _bosses[i];
                if (boss == null || boss.IsDead) continue;
                Vector3 toTarget = boss.transform.position - shooter.position;
                toTarget.y = 0f;
                float distance = toTarget.magnitude;
                if (distance > reach + 1f || distance < 0.001f) continue;
                if (Vector3.Dot(direction, toTarget / distance) < 0.25f) continue;
                boss.TakeDamage(damage, boss.transform.position + Vector3.up,
                    direction, ArenaElement.Rayo, false);
                ((IArenaCombatDirector)this).ReportDamageDealt(damage);
                hits++;
            }

            Vector3 impact = origin + direction * 1.4f;
            ChaosFx.Burst(impact, ArenaElementInfo.Color(ArenaElement.Rayo),
                hits > 0 ? 12 : 5);
            ArenaAudio.Play(ArenaAudio.Sound.Hit, impact, hits > 0 ? 0.6f : 0.3f);
            ArenaJuice.Current.Impact(impact, 0.4f, shooter);
            ArenaJuice.Current.AddTrauma(0.09f);
            if (hits > 0) ChainLightning(origin, damage * 0.35f, shooter);

            CharacterCustomization.Instance?.NotifyMelee();
            NetPlayers?.NotifyMelee(origin, shooter.eulerAngles.y);
            Debug.Log($"[Caos] Espada eléctrica (mazmorra): golpe · impactos={hits}");
        }

        void SpawnBullet(Vector3 origin, Vector3 direction, float speed,
            float damage, ArenaElement bulletElement)
        {
            GameObject shot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shot.name = "DungeonBullet";
            shot.transform.position = origin;
            shot.transform.localScale = Vector3.one * (bulletElement == ArenaElement.Rayo ? 0.24f : 0.19f);
            shot.GetComponent<Renderer>().sharedMaterial = BulletMaterial(bulletElement);

            var projectile = shot.AddComponent<ArenaProjectile>();
            projectile.Configure((IArenaCombatDirector)this, direction, speed, damage, bulletElement);
            NetPlayers?.NotifyShot(origin, direction, speed, damage, bulletElement);
            if (!_bulletLogged)
            {
                Debug.Log($"[Caos] Bala visible (mazmorra): {shot.name} · {weapon} · " +
                          $"{bulletElement} · cargador {_ammo}/{Magazine()}");
                _bulletLogged = true;
            }
            Track(shot, 3.2f);
        }

        // ---------------------------------------------------------- criaturas

        public ArenaMonster SpawnMonster(Vector3 position, float hitPoints,
            float speed, float damage)
        {
            DungeonVariantProfile profile = Profile;
            int shape = profile.Shapes[Random.Range(0, profile.Shapes.Length)];
            return SpawnMonster(position,
                hitPoints * profile.HealthMultiplier,
                speed * profile.SpeedMultiplier,
                damage * profile.DamageMultiplier, shape, profile.Accent);
        }

        ArenaMonster SpawnMonster(Vector3 position, float hitPoints,
            float speed, float damage, int shape, Color accent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "DungeonMonster";
            go.transform.position = position;
            go.transform.localScale = new Vector3(0.82f, 0.9f, 0.82f);

            var health = go.AddComponent<ChaosHealth>();
            health.Configure(hitPoints, false);

            var monster = go.AddComponent<ArenaMonster>();
            monster.Configure(speed, damage, (IArenaCombatDirector)this);
            monster.SetVisualShape(shape, accent);
            _monsters.Add(monster);
            Track(go, 0f);

            ArenaJuice.Current.Spawn(go.transform.position);
            ArenaJuice.Current.Punch(go.transform, 1.2f);
            Debug.Log($"[Caos] Forma de monstruo: {go.name} tipo={shape} HP={hitPoints:0} " +
                $"mazmorra={Profile.Name}");
            return monster;
        }

        static Color BossAccent(ArenaBossKind kind)
        {
            if (kind == ArenaBossKind.Canion) return DungeonPalette.UiCoral;
            if (kind == ArenaBossKind.Tormenta) return DungeonPalette.UiViolet;
            return DungeonPalette.UiCyan;
        }

        static Color ShapeAccent(int shape)
        {
            if (shape == 1) return DungeonPalette.UiViolet;
            if (shape == 2) return DungeonPalette.UiCyan;
            if (shape == 3) return DungeonPalette.UiCoral;
            return new Color(0.84f, 0.16f, 0.20f);
        }

        /// <summary>
        /// Monstruo con una variante de la mazmorra: lanzador de rayos o élite.
        /// Reutiliza ArenaMonster y solo añade el componente de rayo cuando toca.
        /// </summary>
        public ArenaMonster SpawnVariant(Vector3 position, DungeonEnemyKind kind,
            float hitPoints, float speed, float damage)
        {
            DungeonVariantProfile profile = Profile;
            int shape;
            Color accent;
            if (kind == DungeonEnemyKind.Lanzador)
            {
                // Cada mazmorra tiene su propio lanzador y su propio color.
                shape = profile.CasterShape;
                accent = profile.CasterAccent;
            }
            else if (kind == DungeonEnemyKind.Elite || kind == DungeonEnemyKind.Superboss)
            {
                shape = profile.EliteShape;
                accent = profile.EliteAccent;
            }
            else
            {
                shape = profile.Shapes[Random.Range(0, profile.Shapes.Length)];
                accent = profile.Accent;
            }

            float health = hitPoints * profile.HealthMultiplier;
            float moveSpeed = speed * profile.SpeedMultiplier;
            float baseDamage = damage * profile.DamageMultiplier;

            // Cada variante reparte el daño de forma distinta: el lanzador
            // apenas pega en cuerpo a cuerpo pero su rayo es letal; el élite
            // es un tanque de melé con un rayo secundario; el normal no lanza.
            float meleeDamage = baseDamage;
            float rayDamage = 0f;
            float rayInterval = 0f;
            float raySpeed = 0f;

            if (kind == DungeonEnemyKind.Lanzador)
            {
                meleeDamage = baseDamage * 0.65f;
                rayDamage = baseDamage * 2.1f;
                rayInterval = profile.CasterInterval;
                raySpeed = 30f;
            }
            else if (kind == DungeonEnemyKind.Elite)
            {
                meleeDamage = baseDamage * 2.2f;
                rayDamage = baseDamage * 0.9f;
                rayInterval = profile.CasterInterval * 2f;
                raySpeed = 25f;
            }

            ArenaMonster monster = SpawnMonster(position, health, moveSpeed,
                meleeDamage, shape, accent);
            if (monster == null) return null;

            if (kind == DungeonEnemyKind.Lanzador)
            {
                monster.name = "DungeonLanzador_" + profile.Name;
                monster.transform.localScale = new Vector3(0.88f, 0.96f, 0.88f);
                AttachCaster(monster.gameObject, rayInterval, rayDamage, raySpeed, accent);
            }
            else if (kind == DungeonEnemyKind.Elite)
            {
                monster.name = "DungeonElite_" + profile.Name;
                monster.transform.localScale = new Vector3(1.18f, 1.28f, 1.18f);
                AttachCaster(monster.gameObject, rayInterval, rayDamage, raySpeed, accent);
            }

            Debug.Log($"[Caos] Enemigo variante: {monster.name} HP={health:0} " +
                $"melé={meleeDamage:0} rayo={rayDamage:0} mazmorra={profile.Name}");
            return monster;
        }

        void AttachCaster(GameObject host, float interval, float damage, float speed, Color color)
        {
            DungeonBeamCaster caster = host.AddComponent<DungeonBeamCaster>();
            caster.Configure((IArenaCombatDirector)this,
                _player != null ? _player.transform : null, interval, damage, speed, color);
        }

        public ArenaBoss SpawnBoss(Vector3 position, ArenaBossKind kind, int index,
            float hitPoints, float speed, float damage)
        {
            DungeonVariantProfile profile = Profile;
            float health = hitPoints * profile.HealthMultiplier;
            float bossSpeed = speed * profile.SpeedMultiplier;
            float bossDamage = damage * profile.DamageMultiplier;
            Color accent = profile.Id == DungeonVariants.Classic
                ? BossAccent(kind) : profile.Accent;

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "DungeonBoss_" + index + "_" + kind + "_" + profile.Name;
            go.transform.position = position;
            go.transform.localScale = new Vector3(1.3f, 1.2f, 1.3f);

            var healthComponent = go.AddComponent<ChaosHealth>();
            healthComponent.Configure(health, false);

            var boss = go.AddComponent<ArenaBoss>();
            boss.Configure(bossSpeed, bossDamage, (IArenaCombatDirector)this, kind, index,
                0, accent);
            _bosses.Add(boss);
            Track(go, 0f);

            ArenaAudio.Play(ArenaAudio.Sound.Boss, position, 0.9f);
            ArenaJuice.Current.AddTrauma(0.5f);
            ArenaJuice.Current.Spawn(position, true);
            Debug.Log($"[Caos] Jefe de mazmorra: {go.name} HP={health:0} " +
                $"mazmorra={profile.Name}");
            return boss;
        }

        /// <summary>
        /// Segunda fase del guardián final: mismo jefe de Arena, pero más grande,
        /// más resistente y con rayos propios además de sus poderes normales.
        /// </summary>
        public ArenaBoss SpawnSuperBoss(Vector3 position, ArenaBossKind kind, int index,
            float hitPoints, float speed, float damage)
        {
            ArenaBoss boss = SpawnBoss(position, kind, index, hitPoints, speed, damage);
            if (boss == null) return null;

            DungeonVariantProfile profile = Profile;
            boss.name = "DungeonSuperboss_" + kind + "_" + profile.Name;
            boss.transform.localScale = new Vector3(1.8f, 1.7f, 1.8f);
            boss.SetVisualShape(1, profile.Accent);
            AttachCaster(boss.gameObject, profile.CasterInterval,
                damage * profile.DamageMultiplier * 0.55f, 30f, profile.Accent);
            ArenaJuice.Current.AddTrauma(0.4f);
            Debug.Log($"[Caos] SUPERJEFE invocado: {kind} HP={hitPoints:0} " +
                $"daño={damage:0} mazmorra={profile.Name}");
            return boss;
        }

        static Material BulletMaterial(ArenaElement element)
        {
            if (!BulletMaterials.TryGetValue(element, out Material material))
            {
                material = ArenaMaterial.Create(ArenaElementInfo.Color(element), 0f, 0.6f);
                BulletMaterials.Add(element, material);
            }
            return material;
        }

        static Material EnemyBulletMaterial(Color color)
        {
            if (!EnemyBulletMaterials.TryGetValue(color, out Material material))
            {
                material = ArenaMaterial.Create(color);
                EnemyBulletMaterials.Add(color, material);
            }
            return material;
        }

        void Track(GameObject go, float lifetime)
        {
            _spawned.RemoveAll(item => item == null);
            _spawned.Add(go);
            if (lifetime > 0f) Destroy(go, lifetime);
        }

        public void ClearEnemies()
        {
            for (int i = 0; i < _spawned.Count; i++)
                if (_spawned[i] != null) Destroy(_spawned[i]);

            _spawned.Clear();
            _monsters.Clear();
            _bosses.Clear();
        }

        // ------------------------------------------- IArenaCombatDirector

        float IArenaCombatDirector.MonsterSpeed(float baseSpeed) =>
            baseSpeed * (_state != null ? _state.EnemySpeedMultiplier : 1f);

        float IArenaCombatDirector.MonsterDamage(float baseDamage) =>
            baseDamage * (_state != null ? _state.EnemyDamageMultiplier : 1f);

        void IArenaCombatDirector.DamagePlayer(float amount, Vector3 source) =>
            DamagePlayer(amount, source);

        public void DamagePlayer(float amount, Vector3 source)
        {
            if (_director == null || _director.Finished || _director.Paused ||
                _health == null || _health.IsDead) return;
            if (Time.time < _nextTrapHit && amount < 20f) return;

            // Las criaturas ya escalan su daño en MonsterDamage; aquí llega el
            // valor final (o el de una trampa, escalado por el director).
            float finalDamage = amount;
            bool lethal = _health.Current - finalDamage <= 0f;

            if (lethal && _state != null && _state.LethalShield)
            {
                _state.LethalShield = false;
                _health.SetCurrent(1f);
                ShowBanner("¡ESCUDO ANCESTRAL! GOLPE BLOQUEADO", 2.4f);
                ChaosFx.Burst(_player != null ? _player.transform.position : source,
                    new Color(0.45f, 0.78f, 1f), 22);
                ArenaAudio.Play(ArenaAudio.Sound.Upgrade, source, 0.7f);
                return;
            }

            _nextTrapHit = Time.time + 0.35f;
            _health.TakeDamage(finalDamage, "golpe");
            _director.OnPlayerDamaged(finalDamage);

            if (_player != null)
            {
                ChaosFx.Burst(_player.transform.position + Vector3.up, BloodColor, 7);
                Vector3 away = _player.transform.position - source;
                away.y = 0f;
                if (away.sqrMagnitude > 0.01f) _player.AddImpulse(away.normalized * 3.5f);
                ArenaJuice.Current.PlayerHurt(_player.transform.position);
                ArenaAudio.Play(ArenaAudio.Sound.Hurt, _player.transform.position, 0.7f);
            }

            if (_health.IsDead) _director.OnPlayerDefeated();
        }

        public void ChainLightning(Vector3 origin, float damage, Component exclude)
        {
            Component best = null;
            float bestDistance = 7f;

            for (int i = 0; i < _monsters.Count; i++)
            {
                ArenaMonster monster = _monsters[i];
                if (monster == null || monster.IsDead) continue;
                if (exclude != null && monster.gameObject == exclude.gameObject) continue;
                float distance = Vector3.Distance(origin, monster.transform.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = monster;
                }
            }

            for (int i = 0; i < _bosses.Count; i++)
            {
                ArenaBoss boss = _bosses[i];
                if (boss == null || boss.IsDead) continue;
                if (exclude != null && boss.gameObject == exclude.gameObject) continue;
                float distance = Vector3.Distance(origin, boss.transform.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = boss;
                }
            }

            if (best is ArenaMonster targetMonster)
                targetMonster.TakeDamage(damage, origin, Vector3.up, ArenaElement.Rayo, false);
            else if (best is ArenaBoss targetBoss)
                targetBoss.TakeDamage(damage, origin, Vector3.up, ArenaElement.Rayo, false);
            ((IArenaCombatDirector)this).ReportDamageDealt(damage);
        }

        void IArenaCombatDirector.MonsterKilled(ArenaMonster monster)
        {
            if (monster == null) return;
            _monsters.Remove(monster);
            if (_director != null) _director.OnEnemyKilled(monster.transform.position);
        }

        void IArenaCombatDirector.BossDefeated(ArenaBoss boss)
        {
            if (boss == null) return;
            _bosses.Remove(boss);
            if (_director != null) _director.OnBossDefeated(boss);
        }

        public void ShowBanner(string text, float duration = 2f)
        {
            if (_director != null) _director.ShowBanner(text, duration);
        }

        void IArenaCombatDirector.ShowBanner(string text, float duration) => ShowBanner(text, duration);

        void IArenaCombatDirector.ReportDamageDealt(float amount)
        {
            if (_director != null) _director.ReportDamageDealt(amount);
        }

        void IArenaCombatDirector.SpawnEnemyProjectile(Vector3 origin, Vector3 direction,
            float speed, float damage, Color color)
        {
            GameObject shot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shot.name = "DungeonBossBullet";
            shot.transform.position = origin;
            shot.transform.localScale = Vector3.one * 0.34f;
            shot.GetComponent<Renderer>().sharedMaterial = EnemyBulletMaterial(color);

            var projectile = shot.AddComponent<ArenaEnemyProjectile>();
            projectile.Configure((IArenaCombatDirector)this, direction, speed, damage);
            Track(shot, 4.2f);
        }

        void IArenaCombatDirector.SummonMinions(int count, Vector3 origin)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 position = origin + new Vector3(
                    Random.Range(-3.5f, 3.5f), 0f, Random.Range(-3.5f, 3.5f));
                if (_director != null)
                {
                    position = _director.ClampToRoom(position);
                    if (_director.CurrentRoom != null)
                        position.y = _director.CurrentRoom.Center.y + 0.95f;
                }
                SpawnMonster(position, 60f, 3.6f, 14f);
            }
        }
    }
}
