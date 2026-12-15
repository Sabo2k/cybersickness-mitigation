using UnityEngine;
using UnityEngine.Splines;

public class PathController : MonoBehaviour
{
    [SerializeField] SplineAnimate animate;
    [SerializeField] GameObject startCanvas;
    [SerializeField] GameObject endCanvas;

    void OnEnable()  => animate.Completed += OnRideCompleted;
    void OnDisable() => animate.Completed -= OnRideCompleted;

    // Called by the Start button
    public void StartRide() {
        startCanvas.SetActive(false);
        endCanvas.SetActive(false);
        animate.Play();
    }

    // Called by the Reset button
    public void ResetToStart() {
        animate.Restart(false);   // back to the beginning, without playing
        endCanvas.SetActive(false);
        startCanvas.SetActive(true);
    }

    void OnRideCompleted() => endCanvas.SetActive(true);
}