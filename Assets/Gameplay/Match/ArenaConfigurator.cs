using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Gestor responsable de adaptar la geometrÃ­a fÃ­sica, muros de contenciÃ³n y porterÃ­as del estadio
    /// en funciÃ³n de la modalidad de partido activa (<see cref="MatchMode.OneVsOne"/> o <see cref="MatchMode.TwoVsTwo"/>).
    /// Activa o desactiva los conjuntos de GameObjects respectivos y calcula con <see cref="TryGetPlayRect"/>
    /// el rectÃ¡ngulo perimetral interior jugable en coordenadas XZ que utiliza <see cref="Player.PlayerPlayAreaBounds"/>
    /// para penalizar o reubicar a los jugadores que salten por encima de las paredes.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject raÃ­z del tema o prefab de arena (ej. "ArenaTheme_ChineseCastle", "ArenaTheme_Ruis", etc.)
    /// dentro de las escenas de partido ("SceneOnlineMatch", "Training2players", etc.).
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="scenario1v1"/> / <see cref="scenario2v2"/>: RaÃ­ces de muros y colisionadores para 1v1 y 2v2.
    /// - <see cref="goals1v1"/> / <see cref="goals2v2"/>: RaÃ­ces de estructuras de porterÃ­as para cada formato.
    /// - <see cref="outerRing"/>: Anillo o grada exterior opcional para estadios grandes de 2v2.
    /// </summary>
    public class ArenaConfigurator : MonoBehaviour
    {
        [Header("Scenario (Walls)")]
        [Tooltip("Contenedor de paredes y lÃ­mites perimetrales para partidos 1vs1.")]
        [SerializeField] private GameObject scenario1v1;
        [Tooltip("Contenedor de paredes y lÃ­mites perimetrales ampliados para partidos 2vs2.")]
        [SerializeField] private GameObject scenario2v2;

        [Header("Goals")]
        [Tooltip("Contenedor de porterÃ­as situadas a distancia adecuada para 1vs1.")]
        [SerializeField] private GameObject goals1v1;
        [Tooltip("Contenedor de porterÃ­as situadas para el campo ampliado de 2vs2.")]
        [SerializeField] private GameObject goals2v2;

        [Header("Play Area")]
        [Tooltip("Anillo perimetral o grada adicional que rodea el campo en partidos 2vs2.")]
        [SerializeField] private GameObject outerRing; // opcional

        /// <summary>
        /// Activa los GameObjects de escenario y porterÃ­as correspondientes a la modalidad indicada,
        /// desactivando los de la modalidad opuesta.
        /// </summary>
        /// <param name="mode">Modalidad de partido a aplicar (1vs1 o 2vs2).</param>
        public void Apply(MatchMode mode)
        {
            bool is2v2 = mode == MatchMode.TwoVsTwo;

            if (scenario1v1) scenario1v1.SetActive(!is2v2);
            if (scenario2v2) scenario2v2.SetActive(is2v2);

            if (goals1v1) goals1v1.SetActive(!is2v2);
            if (goals2v2) goals2v2.SetActive(is2v2);

            if (outerRing) outerRing.SetActive(is2v2);
        }

        /// <summary>
        /// Calcula el rectÃ¡ngulo XZ interior del campo activo (1v1 / 2v2) a partir de los colliders
        /// de las paredes perimetrales. Quien sobrepase estas cotas se considera fuera de lÃ­mites.
        /// Aplica un margen de seguridad interno (pad) para anticipar colisiones de salida.
        /// </summary>
        /// <param name="minX">Cota mÃ­nima en el eje X.</param>
        /// <param name="maxX">Cota mÃ¡xima en el eje X.</param>
        /// <param name="minZ">Cota mÃ­nima en el eje Z.</param>
        /// <param name="maxZ">Cota mÃ¡xima en el eje Z.</param>
        /// <returns>True si se pudo encapsular al menos un collider y las cotas son vÃ¡lidas; False en caso contrario.</returns>
        public bool TryGetPlayRect(out float minX, out float maxX, out float minZ, out float maxZ)
        {
            minX = maxX = minZ = maxZ = 0f;
            GameObject scenario = MatchRuntime.Mode == MatchMode.TwoVsTwo ? scenario2v2 : scenario1v1;
            if (scenario == null || !scenario.activeInHierarchy)
                scenario = scenario1v1 != null && scenario1v1.activeInHierarchy ? scenario1v1 : scenario2v2;
            if (scenario == null)
                return false;

            Transform root = scenario.transform;
            bool any = false;
            Bounds b = default;
            for (int i = 0; i < root.childCount; i++)
            {
                var col = root.GetChild(i).GetComponent<Collider>();
                if (col == null || !col.enabled)
                    continue;
                if (!any)
                {
                    b = col.bounds;
                    any = true;
                }
                else
                    b.Encapsulate(col.bounds);
            }

            if (!any)
            {
                var cols = scenario.GetComponentsInChildren<Collider>(false);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] == null || !cols[i].enabled)
                        continue;
                    if (!any)
                    {
                        b = cols[i].bounds;
                        any = true;
                    }
                    else
                        b.Encapsulate(cols[i].bounds);
                }
            }

            if (!any)
                return false;

            const float pad = 0.85f;
            minX = b.min.x + pad;
            maxX = b.max.x - pad;
            minZ = b.min.z + pad;
            maxZ = b.max.z - pad;
            return maxX > minX && maxZ > minZ;
        }

        /// <summary>
        /// Aplica la configuraciÃ³n dimensional de la arena en cuanto el objeto despierta en escena.
        /// </summary>
        private void Awake()
        {
            Apply(MatchRuntime.Mode);
        }
    }
}