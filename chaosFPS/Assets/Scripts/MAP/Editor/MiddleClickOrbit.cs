using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public class Fusion360Navigation
{
    static Fusion360Navigation()
    {
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        Event e = Event.current;

        // Shift + 마우스 휠(2번 버튼) 드래그 시 Fusion 360처럼 궤도 회전(Orbit)
        if (e.shift && e.type == EventType.MouseDrag && e.button == 2)
        {
            Vector2 delta = e.delta;
            Quaternion rotation = sceneView.rotation;

            // 마우스 이동량에 따라 상하(X축), 좌우(Y축) 회전 적용 (감도: 0.3f)
            rotation = Quaternion.AngleAxis(delta.x * 0.3f, Vector3.up) * rotation;
            rotation = Quaternion.AngleAxis(delta.y * 0.3f, rotation * Vector3.right) * rotation;

            sceneView.rotation = rotation;
            e.Use(); // 기본 동작과 충돌 방지
        }
    }
}