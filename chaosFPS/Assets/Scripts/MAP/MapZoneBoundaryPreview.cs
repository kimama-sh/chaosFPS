using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
public sealed class MapZoneBoundaryPreview : MonoBehaviour
{
    [Serializable]
    public struct Segment
    {
        public Vector3 start;
        public Vector3 end;
        public Color color;

        public Segment(Vector3 start, Vector3 end, Color color)
        {
            this.start = start;
            this.end = end;
            this.color = color;
        }
    }

    [Serializable]
    public struct ZoneLabel
    {
        public string text;
        public Vector3 position;
        public Color color;

        public ZoneLabel(string text, Vector3 position, Color color)
        {
            this.text = text;
            this.position = position;
            this.color = color;
        }
    }

    [SerializeField, Min(0.01f)] private float lineWidth = 0.09f;
    [SerializeField, Min(0.01f)] private float lineHeight = 0.035f;
    [SerializeField] private List<Segment> segments = new List<Segment>();
    [SerializeField] private List<ZoneLabel> labels = new List<ZoneLabel>();

    public void SetData(List<Segment> newSegments, List<ZoneLabel> newLabels)
    {
        segments = newSegments != null
            ? new List<Segment>(newSegments)
            : new List<Segment>();
        labels = newLabels != null
            ? new List<ZoneLabel>(newLabels)
            : new List<ZoneLabel>();
    }

    private void OnDrawGizmos()
    {
        Color previousColor = Gizmos.color;
        Matrix4x4 previousMatrix = Gizmos.matrix;

        foreach (Segment segment in segments)
        {
            Vector3 direction = segment.end - segment.start;
            float length = direction.magnitude;
            if (length <= 0.001f)
                continue;

            Vector3 center = (segment.start + segment.end) * 0.5f;
            Gizmos.color = segment.color;
            Gizmos.matrix = Matrix4x4.TRS(
                center,
                Quaternion.LookRotation(direction / length, Vector3.up),
                Vector3.one);
            Gizmos.DrawCube(Vector3.zero, new Vector3(lineWidth, lineHeight, length));
        }

        Gizmos.matrix = previousMatrix;
        Gizmos.color = previousColor;

#if UNITY_EDITOR
        foreach (ZoneLabel zoneLabel in labels)
        {
            GUIStyle style = new GUIStyle(EditorStyles.boldLabel);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 12;
            style.normal.textColor = zoneLabel.color;
            Handles.Label(zoneLabel.position, zoneLabel.text, style);
        }
#endif
    }
}
