using System.Collections;
using nickmaltbie.MinimapTools.Icon;
using nickmaltbie.MinimapTools.Minimap.Simple;
using UnityEngine;

[RequireComponent(typeof(FixedSizeSpriteIcon))]
public sealed class PortalMinimapMarker : MonoBehaviour
{
    private SimpleStaticMinimap minimap;
    private FixedSizeSpriteIcon icon;
    private Coroutine registration;

    private void OnEnable()
    {
        registration = StartCoroutine(RegisterIcon());
    }

    private IEnumerator RegisterIcon()
    {
        // 미니맵이 UI를 초기화할 시간을 줘요.
        yield return null;
        registration = null;

        minimap = FindObjectOfType<SimpleStaticMinimap>(true);
        icon = GetComponent<FixedSizeSpriteIcon>();
        if (LegsMinimapArt.Portal != null)
            icon.sprite = LegsMinimapArt.Portal;

        if (minimap != null)
            minimap.AddIcon(icon);
    }

    private void OnDisable()
    {
        if (registration != null)
        {
            StopCoroutine(registration);
            registration = null;
        }

        if (minimap != null && icon != null)
            minimap.RemoveIcon(icon);
    }
}
