using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.XR;

[RequireComponent(typeof(XROrigin))]
public class AlignViewOnStart : MonoBehaviour {

    public SplineContainer path;

    IEnumerator Start() {
        yield return new WaitUntil(IsWorn);
        yield return new WaitForSeconds(2f); // Zeit zum Zurechtrücken
        Align();
        GetComponent<SplineAnimate>().Play();
    }

    bool IsWorn() {
        var hmd = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (!hmd.isValid) return false;
        return !hmd.TryGetFeatureValue(UnityEngine.XR.CommonUsages.userPresence, out bool worn) || worn;
    }

    public void Align() {
        Vector3 direction = path.EvaluatePosition(0.05f) - path.EvaluatePosition(0f);
        direction.y = 0f;
        GetComponent<XROrigin>().MatchOriginUpCameraForward(Vector3.up, direction.normalized);
        Transform cam = GetComponent<XROrigin>().Camera.transform;
        Debug.Log($"ALIGN lief, Restwinkel: {Vector3.SignedAngle(Vector3.ProjectOnPlane(cam.forward, Vector3.up), direction, Vector3.up)}");
    }
}
