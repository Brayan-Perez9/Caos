using UnityEngine;

namespace Caos.Player
{
    /// <summary>
    /// Tres campeones jugables con nombre propio. El Explorador es el
    /// pachoncito de siempre; Panda y Pollito se codifican con nuevos valores
    /// al final de Costumes para que el avatar remoto los reciba sin tocar la red.
    /// </summary>
    public static class CaosCharacterCatalog
    {
        public const int Explorer = 0;
        public const int Panda = 1;
        public const int Chick = 2;
        public const int Count = 3;

        public const int ExplorerCostume = 0;
        public const int PandaCostume = 3;
        public const int ChickCostume = 4;

        public static readonly string[] Names =
        {
            "Capi Pachón", "Mochi Bambú", "Pío Rayo"
        };

        public static readonly string[] Descriptions =
        {
            "El pachoncito de siempre: panza blanca y casco de aviador.",
            "Orejas, parches negros y un diente de bambú. Va sin gorro.",
            "Amarillo, pico afilado, alas y casco de aviador. Pío, y truena."
        };

        public static readonly Color[] Colors =
        {
            new Color32(226, 85, 79, 255),
            new Color32(58, 60, 72, 255),
            new Color32(246, 210, 92, 255)
        };

        public static int Resolve(CharacterCustomization character)
        {
            if (character == null) return Explorer;
            if (character.CostumeIndex == PandaCostume) return Panda;
            if (character.CostumeIndex == ChickCostume) return Chick;
            return Explorer;
        }

        /// <summary>
        /// Aplica el preset completo usando los setters existentes: cada uno
        /// limpia la skin equipada, guarda al salir y sincroniza el índice de
        /// atuendo que ya viaja en CaosNetPlayers.
        /// </summary>
        public static void Apply(int index, CharacterCustomization character)
        {
            if (character == null) return;
            if (index < 0 || index >= Count) index = Explorer;

            int costume = index == Panda ? PandaCostume
                : index == Chick ? ChickCostume : ExplorerCostume;
            int hat = index == Panda ? 10 : 0; // Panda sin gorro; los otros con aviador

            character.SetCostume(costume);
            character.SetColor(Colors[index]);
            character.SetHat(hat);
            character.SetShirt(0);
            character.SetPants(0);
            character.SetFace(0);
            character.SetBuild(0);
            character.Save();

            Debug.Log($"[Caos] Personaje elegido: {Names[index]} " +
                $"(atuendo={costume}, gorro={hat})");
        }
    }
}
