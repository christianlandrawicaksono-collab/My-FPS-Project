using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Satu baris panduan kontrol ("Controls & Field Manual"):
    /// keycap chamfer di kiri (Chakra Petch Bold) + deskripsi tajam di kanan (Inter Regular).
    /// </summary>
    [DisallowMultipleComponent]
    public class TacticalKeyRow : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image keycapBg;
        [SerializeField] private UnityEngine.UI.Image keycapBorder;
        [SerializeField] private TextMeshProUGUI keyText;
        [SerializeField] private TextMeshProUGUI descriptionText;

        public void WireReferences(
            UnityEngine.UI.Image bg,
            UnityEngine.UI.Image border,
            TextMeshProUGUI keyTmp,
            TextMeshProUGUI descTmp)
        {
            keycapBg = bg;
            keycapBorder = border;
            keyText = keyTmp;
            descriptionText = descTmp;
        }

        public void SetRow(string keyLabel, string description, Color keyAccent)
        {
            if (keyText != null)
            {
                keyText.text = keyLabel;
                keyText.color = keyAccent;
            }
            if (keycapBorder != null)
            {
                keycapBorder.color = new Color(keyAccent.r, keyAccent.g, keyAccent.b, 0.45f);
            }
            if (descriptionText != null)
            {
                descriptionText.text = description;
            }
        }
    }
}
