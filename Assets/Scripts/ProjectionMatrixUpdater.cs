using UnityEngine;

[ExecuteAlways]
public class ProjectionMatrixUpdater : MonoBehaviour
{
    public Camera sourceCamera;
    public Material targetMaterial;
    public string matrixPropertyName = "_UserViewProjection";

    void LateUpdate()
    {
        if (sourceCamera == null || targetMaterial == null) return;

        Matrix4x4 viewMatrix = sourceCamera.worldToCameraMatrix;
        Matrix4x4 projMatrix = sourceCamera.projectionMatrix;
        Matrix4x4 viewProj = projMatrix * viewMatrix;

        targetMaterial.SetMatrix(matrixPropertyName, viewProj);
    }
}
