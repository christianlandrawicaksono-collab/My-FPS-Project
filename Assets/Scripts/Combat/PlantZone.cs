using System.Collections.Generic;
using UnityEngine;

namespace FPSFramework.Combat
{
    /// <summary>
    /// Menandai area resmi penanaman bom (Plant Zone) untuk Site A dan Site B:
    /// - Memiliki batas visual (Hazard Striping) di lantai dan penanda teks 3D.
    /// - Menyediakan API statis untuk mengecek apakah posisi pemain atau bot berada di dalam zona tanam.
    /// </summary>
    public class PlantZone : MonoBehaviour
    {
        public static readonly List<PlantZone> AllZones = new List<PlantZone>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearStaticRegistry()
        {
            AllZones.Clear();
        }

        [Header("Identitas Site")]
        [SerializeField] private string siteName = "Site A";
        [SerializeField] private Vector3 zoneSize = new Vector3(8f, 3f, 8f);

        public string SiteName { get => siteName; set => siteName = value; }
        public Vector3 ZoneSize { get => zoneSize; set => zoneSize = value; }

        public void ConfigureZone(string name, Vector3 size)
        {
            siteName = name;
            zoneSize = size;
        }

        private void OnEnable()
        {
            if (!AllZones.Contains(this)) AllZones.Add(this);
        }

        private void OnDisable()
        {
            AllZones.Remove(this);
        }

        /// <summary>
        /// Mengecek apakah posisi dunia berada di dalam salah satu zona penanaman C4.
        /// </summary>
        public static bool IsPositionInPlantZone(Vector3 worldPos, out string site)
        {
            foreach (var zone in AllZones)
            {
                if (zone == null) continue;

                Vector3 localPos = zone.transform.InverseTransformPoint(worldPos);
                Vector3 half = zone.zoneSize * 0.5f;

                if (Mathf.Abs(localPos.x) <= half.x && Mathf.Abs(localPos.z) <= half.z &&
                    localPos.y >= -0.5f && localPos.y <= zone.zoneSize.y)
                {
                    site = zone.siteName;
                    return true;
                }
            }

            // Fallback koordinat matematis ketat jika komponen PlantZone belum terdaftar di AllZones
            if (AllZones.Count == 0)
            {
                // Site A Pelat Kuning: X [17.0, 25.0], Z [55.75, 62.25]
                if (worldPos.x >= 17.0f && worldPos.x <= 25.0f && worldPos.z >= 55.75f && worldPos.z <= 62.25f && worldPos.y >= -0.5f && worldPos.y <= 3.5f)
                {
                    site = "Site A";
                    return true;
                }

                // Site B Pelat Kuning: X [-21.5, -15.5], Z [48.0, 54.0]
                if (worldPos.x >= -21.5f && worldPos.x <= -15.5f && worldPos.z >= 48.0f && worldPos.z <= 54.0f && worldPos.y >= -0.5f && worldPos.y <= 3.5f)
                {
                    site = "Site B";
                    return true;
                }
            }

            site = "";
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            bool isA = !string.IsNullOrEmpty(siteName) && siteName.Contains("A");
            Gizmos.color = isA ? new Color(1f, 0.4f, 0.1f, 0.35f) : new Color(0.2f, 0.8f, 1f, 0.35f);
            Vector3 center = transform.position + Vector3.up * (zoneSize.y * 0.5f);
            Gizmos.DrawCube(center, zoneSize);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(center, zoneSize);
        }
    }
}
