using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace RoomTest
{
    /// <summary>
    /// Prueba mínima: ¿llega a la app la sala escaneada de Meta (Configuración del espacio)?
    ///  1) Pide el permiso de escena (com.oculus.permission.USE_SCENE) y, al concederlo, reinicia los gestores.
    ///  2) Enciende el passthrough (ARCameraManager en la cámara).
    ///  3) Dibuja los planos (suelo verde, paredes azules, techo amarillo, resto blanco) y las cajas de los muebles (naranja).
    ///  4) Muestra un panel delante de la cara con el estado y lo escribe en logcat con la etiqueta [ROOMTEST].
    /// </summary>
    public class RoomProbe : MonoBehaviour
    {
        const string ScenePermission = "com.oculus.permission.USE_SCENE";

        public ARSession session;
        public ARCameraManager cameraManager;
        public ARPlaneManager planeManager;
        public ARBoundingBoxManager boxManager;
        public Camera head;
        public Material lineMaterial;

        string m_Permission = "comprobando…";
        TextMesh m_Text;
        float m_NextRefresh, m_NextLog;
        readonly Dictionary<TrackableId, LineRenderer> m_Lines = new Dictionary<TrackableId, LineRenderer>();

        void Start()
        {
            BuildHud();
            RequestPermission();
        }

        // ------------------------------------------------------------------ permiso

        void RequestPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(ScenePermission))
            {
                m_Permission = "SÍ";
                RestartManagers();
                return;
            }
            m_Permission = "pidiendo… (acepta el aviso)";
            var cb = new UnityEngine.Android.PermissionCallbacks();
            cb.PermissionGranted += _ => { m_Permission = "SÍ (recién concedido)"; RestartManagers(); };
            cb.PermissionDenied += _ => { m_Permission = "NO (denegado)"; Debug.LogWarning("[ROOMTEST] Permiso de escena denegado"); };
            UnityEngine.Android.Permission.RequestUserPermission(ScenePermission, cb);
#else
            m_Permission = "no aplica (editor)";
#endif
        }

        void OnApplicationFocus(bool focus)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (focus && !m_Permission.StartsWith("SÍ") && UnityEngine.Android.Permission.HasUserAuthorizedPermission(ScenePermission))
            {
                m_Permission = "SÍ (concedido fuera)";
                RestartManagers();
            }
#endif
        }

        void RestartManagers()
        {
            // Si los gestores arrancaron sin permiso no reciben nada: se apagan y se vuelven a encender.
            foreach (Behaviour b in new Behaviour[] { planeManager, boxManager })
            {
                if (b == null) continue;
                b.enabled = false;
                b.enabled = true;
            }
            Debug.Log("[ROOMTEST] Permiso de escena concedido: gestores reiniciados");
        }

        // ------------------------------------------------------------------ panel

        void BuildHud()
        {
            var go = new GameObject("Panel de estado");
            m_Text = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_Text.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            m_Text.fontSize = 48;
            m_Text.characterSize = 0.012f;
            m_Text.anchor = TextAnchor.MiddleCenter;
            m_Text.alignment = TextAlignment.Left;
            m_Text.color = Color.white;
        }

        void LateUpdate()
        {
            if (head != null && m_Text != null)
            {
                // El panel sigue a la cabeza con suavidad, 1,2 m delante y un poco abajo
                var t = m_Text.transform;
                Vector3 fwd = head.transform.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 goal = head.transform.position + fwd * 1.2f + Vector3.down * 0.15f;
                t.position = Vector3.Lerp(t.position, goal, Time.deltaTime * 3f);
                t.rotation = Quaternion.LookRotation(t.position - head.transform.position, Vector3.up);
            }

            if (Time.time < m_NextRefresh) return;
            m_NextRefresh = Time.time + 0.5f;
            string status = BuildStatus();
            if (m_Text != null) m_Text.text = status;
            if (Time.time >= m_NextLog)
            {
                m_NextLog = Time.time + 5f;
                Debug.Log("[ROOMTEST] " + status.Replace("\n", " | "));
            }
        }

        string BuildStatus()
        {
            int floor = 0, walls = 0, ceiling = 0, other = 0, boxes = 0;
            var alive = new HashSet<TrackableId>();

            if (planeManager != null && planeManager.subsystem != null)
                foreach (var p in planeManager.trackables)
                {
                    var c = p.classifications;
                    Color col;
                    if ((c & PlaneClassifications.Floor) != 0) { floor++; col = Color.green; }
                    else if ((c & PlaneClassifications.WallFace) != 0) { walls++; col = new Color(0.2f, 0.6f, 1f); }
                    else if ((c & PlaneClassifications.Ceiling) != 0) { ceiling++; col = Color.yellow; }
                    else { other++; col = Color.white; }
                    alive.Add(p.trackableId);
                    DrawPlane(p, col);
                }

            if (boxManager != null && boxManager.subsystem != null)
                foreach (var b in boxManager.trackables)
                {
                    boxes++;
                    alive.Add(b.trackableId);
                    DrawBox(b, new Color(1f, 0.55f, 0.1f));
                }

            // Quita las líneas de lo que ya no existe
            var gone = new List<TrackableId>();
            foreach (var kv in m_Lines) if (!alive.Contains(kv.Key) || kv.Value == null) gone.Add(kv.Key);
            foreach (var id in gone) { if (m_Lines[id] != null) Destroy(m_Lines[id].gameObject); m_Lines.Remove(id); }

            var sb = new StringBuilder();
            sb.AppendLine("PRUEBA DE SALA (Meta Quest)");
            sb.AppendLine($"Permiso de escena: {m_Permission}");
            sb.AppendLine($"Sesión AR: {ARSession.state}");
            sb.AppendLine($"Passthrough: {(cameraManager != null && cameraManager.subsystem != null && cameraManager.subsystem.running ? "activo" : "NO")}");
            sb.AppendLine($"Subsistema planos: {Ok(planeManager != null ? planeManager.subsystem : null)}   cajas: {Ok(boxManager != null ? boxManager.subsystem : null)}");
            sb.AppendLine($"Suelo: {floor}   Paredes: {walls}   Techo: {ceiling}   Otros: {other}");
            sb.AppendLine($"Muebles (cajas): {boxes}");
            if (floor == 0 && walls == 0 && m_Permission.StartsWith("SÍ") && Time.timeSinceLevelLoad > 5f)
                sb.Append("Sin sala: Ajustes › Entorno físico › Configuración del espacio");
            return sb.ToString();
        }

        static string Ok(ISubsystem s) => s == null ? "NO EXISTE" : s.running ? "funcionando" : "parado";

        // ------------------------------------------------------------------ dibujo

        LineRenderer GetLine(TrackableId id, Transform parent, Color col)
        {
            if (!m_Lines.TryGetValue(id, out var lr) || lr == null)
            {
                var go = new GameObject("Contorno");
                go.transform.SetParent(parent, false);
                lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.widthMultiplier = 0.015f;
                lr.loop = false;
                lr.sharedMaterial = lineMaterial;
                m_Lines[id] = lr;
            }
            lr.startColor = lr.endColor = col;
            return lr;
        }

        void DrawPlane(ARPlane plane, Color col)
        {
            var lr = GetLine(plane.trackableId, plane.transform, col);
            var boundary = plane.boundary;
            if (boundary.Length < 2) return;
            lr.positionCount = boundary.Length + 1;
            for (int i = 0; i <= boundary.Length; i++)
            {
                Vector2 b = boundary[i % boundary.Length];
                lr.SetPosition(i, new Vector3(b.x, 0f, b.y));
            }
        }

        static readonly int[] s_BoxPath = { 0, 1, 2, 3, 0, 4, 5, 1, 5, 6, 2, 6, 7, 3, 7, 4 };

        void DrawBox(ARBoundingBox box, Color col)
        {
            var lr = GetLine(box.trackableId, box.transform, col);
            Vector3 h = box.size * 0.5f;
            var c = new[]
            {
                new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, -h.y, h.z), new Vector3(-h.x, -h.y, h.z),
                new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z),
            };
            lr.positionCount = s_BoxPath.Length;
            for (int i = 0; i < s_BoxPath.Length; i++) lr.SetPosition(i, c[s_BoxPath[i]]);
        }
    }
}
