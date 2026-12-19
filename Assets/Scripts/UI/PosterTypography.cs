using TMPro;
using UnityEngine;

// Scene and prefab labels already carry the display font. Runtime labels share it here.
internal static class PosterTypography
{
    internal static TMP_FontAsset Display => Resources.Load<TMP_FontAsset>("UI/Sentosa Display");
}
