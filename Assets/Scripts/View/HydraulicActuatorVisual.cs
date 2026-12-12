using System;
using UnityEngine;

namespace SeismicSimulator.View
{
    /// <summary>
    /// Anima visualmente los actuadores hidráulicos laterales (X y Z) entre los anclajes fijos
    /// del laboratorio y la plataforma móvil de la mesa sísmica en cada frame.
    /// </summary>
    public class HydraulicActuatorVisual : MonoBehaviour
    {
        [Serializable]
        public class ActuatorLink
        {
            public Transform fixedBaseAnchor;
            public Transform tableMountAnchor;
            public Transform barrelCylinder;
            public Transform pistonRodCylinder;
            public float barrelHalfLength = 0.75f;
            public float rodRadius = 0.06f;
        }

        [SerializeField] private ActuatorLink[] actuators;

        private void LateUpdate()
        {
            if (actuators == null)
            {
                return;
            }

            for (int i = 0; i < actuators.Length; i++)
            {
                UpdateActuator(actuators[i]);
            }
        }

        private static void UpdateActuator(ActuatorLink link)
        {
            if (link == null || link.fixedBaseAnchor == null || link.tableMountAnchor == null)
            {
                return;
            }

            Vector3 basePos = link.fixedBaseAnchor.position;
            Vector3 mountPos = link.tableMountAnchor.position;
            Vector3 span = mountPos - basePos;
            float dist = span.magnitude;
            if (dist < 0.05f)
            {
                return;
            }

            Vector3 dir = span / dist;
            Quaternion orient = Quaternion.FromToRotation(Vector3.up, dir);

            if (link.barrelCylinder != null)
            {
                link.barrelCylinder.position = basePos + dir * link.barrelHalfLength;
                link.barrelCylinder.rotation = orient;
            }

            if (link.pistonRodCylinder != null)
            {
                // Rod extends continuously from inside the barrel out to the table clevis mount
                Vector3 rodStart = basePos + dir * (link.barrelHalfLength * 0.65f);
                Vector3 rodSpan = mountPos - rodStart;
                float rodLen = Mathf.Max(0.10f, rodSpan.magnitude);
                link.pistonRodCylinder.position = (rodStart + mountPos) * 0.5f;
                link.pistonRodCylinder.rotation = orient;
                link.pistonRodCylinder.localScale = new Vector3(link.rodRadius * 2f, rodLen * 0.5f, link.rodRadius * 2f);
            }
        }
    }
}
