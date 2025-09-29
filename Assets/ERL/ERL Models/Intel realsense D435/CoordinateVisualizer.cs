using UnityEngine;

namespace Robots.UR16e
{
public class CoordinateVisualizer : MonoBehaviour
{
    [Header("References")]
    public CoordinateReceiver coordinateReceiver;
    
    [Header("Visualization")]
    public GameObject targetObject; // Object to move based on coordinates
    public bool useLocalCoordinates = true; // If false, uses world coordinates
    public Vector3 coordinateOffset = Vector3.zero; // Offset to apply to coordinates
    public Vector3 coordinateScale = Vector3.one; // Scale to apply to coordinates
    
    [Header("Filtering")]
    public float minConfidence = 0.5f; // Minimum confidence to use coordinates
    public bool smoothMovement = true;
    public float smoothingFactor = 0.1f;
    
    [Header("Debug")]
    public bool showDebugInfo = true;
    
    private Vector3 targetPosition;
    private Vector3 currentPosition;
    
    void Start()
    {
        // If no coordinate receiver assigned, try to find one
        if (coordinateReceiver == null)
        {
            coordinateReceiver = FindObjectOfType<CoordinateReceiver>();
        }
        
        if (coordinateReceiver == null)
        {
            Debug.LogError("No CoordinateReceiver found! Please assign one or add a CoordinateReceiver to the scene.");
            return;
        }
        
        // Subscribe to coordinate events
        coordinateReceiver.OnCoordinatesReceived += OnCoordinatesReceived;
        
        // Initialize position
        currentPosition = useLocalCoordinates ? transform.localPosition : transform.position;
        targetPosition = currentPosition;
        
        // If no target object assigned, use this object
        if (targetObject == null)
        {
            targetObject = gameObject;
        }
    }
    
    void Update()
    {
        // Smooth movement towards target position
        if (smoothMovement)
        {
            currentPosition = Vector3.Lerp(currentPosition, targetPosition, smoothingFactor);
        }
        else
        {
            currentPosition = targetPosition;
        }
        
        // Apply position to target object
        if (targetObject != null)
        {
            if (useLocalCoordinates)
            {
                targetObject.transform.localPosition = currentPosition;
            }
            else
            {
                targetObject.transform.position = currentPosition;
            }
        }
    }
    
    private void OnCoordinatesReceived(Vector3 coordinates, float confidence)
    {
        // Only use coordinates if confidence is above threshold
        if (confidence >= minConfidence)
        {
            // Apply offset and scale to coordinates
            Vector3 processedCoordinates = Vector3.Scale(coordinates, coordinateScale) + coordinateOffset;
            
            // Update target position
            targetPosition = processedCoordinates;
            
            if (showDebugInfo)
            {
                Debug.Log($"Moving to coordinates: {processedCoordinates} (confidence: {confidence:F3})");
            }
        }
        else if (showDebugInfo)
        {
            Debug.Log($"Ignoring coordinates due to low confidence: {confidence:F3} < {minConfidence}");
        }
    }
    
    // Public methods for external control
    public void SetCoordinateOffset(Vector3 offset)
    {
        coordinateOffset = offset;
    }
    
    public void SetCoordinateScale(Vector3 scale)
    {
        coordinateScale = scale;
    }
    
    public void SetMinConfidence(float confidence)
    {
        minConfidence = confidence;
    }
    
    public Vector3 GetCurrentPosition()
    {
        return currentPosition;
    }
    
    public Vector3 GetTargetPosition()
    {
        return targetPosition;
    }
    
    void OnDestroy()
    {
        // Unsubscribe from events
        if (coordinateReceiver != null)
        {
            coordinateReceiver.OnCoordinatesReceived -= OnCoordinatesReceived;
        }
    }
    
    // Debug GUI
    void OnGUI()
    {
        if (!showDebugInfo) return;
        
        GUILayout.BeginArea(new Rect(320, 10, 300, 200));
        GUILayout.Label("Coordinate Visualizer", GUI.skin.box);
        
        GUILayout.Label($"Current Position: {currentPosition}");
        GUILayout.Label($"Target Position: {targetPosition}");
        GUILayout.Label($"Min Confidence: {minConfidence:F2}");
        
        GUILayout.Space(10);
        
        GUILayout.Label("Offset:");
        GUILayout.Label($"X: {coordinateOffset.x:F2} Y: {coordinateOffset.y:F2} Z: {coordinateOffset.z:F2}");
        
        GUILayout.Label("Scale:");
        GUILayout.Label($"X: {coordinateScale.x:F2} Y: {coordinateScale.y:F2} Z: {coordinateScale.z:F2}");
        
        GUILayout.Space(10);
        
        minConfidence = GUILayout.HorizontalSlider(minConfidence, 0f, 1f);
        GUILayout.Label($"Min Confidence: {minConfidence:F2}");
        
        GUILayout.EndArea();
    }
}
}
