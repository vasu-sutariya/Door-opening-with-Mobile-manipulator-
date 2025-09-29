# RealSense Coordinate Streaming Setup

This setup allows you to stream 3D coordinates from Intel RealSense camera detection to Unity via socket communication.

## Files Created

1. **socket_server.py** - Python socket server for streaming coordinates
2. **test.py** - Modified RealSense detection script (now includes socket streaming)
3. **CoordinateReceiver.cs** - Unity script to receive coordinates from Python
4. **CoordinateVisualizer.cs** - Unity script to visualize received coordinates

## Setup Instructions

### 1. Python Setup

1. Make sure you have the required Python packages:
   ```bash
   pip install pyrealsense2 opencv-python numpy
   ```

2. Ensure you have the reference files:
   - `handle_ref/template.png`
   - `handle_ref/hsv_hist.npy`

3. Run the Python script:
   ```bash
   python test.py
   ```

The script will:
- Start the RealSense camera
- Begin object detection
- Start a socket server on `localhost:8888`
- Stream detected coordinates to any connected Unity clients

### 2. Unity Setup

1. **Add CoordinateReceiver to your scene:**
   - Create an empty GameObject
   - Add the `CoordinateReceiver` script to it
   - Configure the connection settings (default: localhost:8888)

2. **Add CoordinateVisualizer (optional):**
   - Create a GameObject you want to move based on coordinates
   - Add the `CoordinateVisualizer` script to it
   - Assign the CoordinateReceiver reference
   - Configure visualization settings

3. **Run Unity:**
   - The CoordinateReceiver will automatically connect to the Python server
   - You'll see debug information in the Game view
   - Objects will move based on detected coordinates

## Usage

### Getting Coordinates in Your Scripts

```csharp
public class MyScript : MonoBehaviour
{
    public CoordinateReceiver coordinateReceiver;
    
    void Start()
    {
        // Subscribe to coordinate events
        coordinateReceiver.OnCoordinatesReceived += OnCoordinatesReceived;
    }
    
    private void OnCoordinatesReceived(Vector3 coordinates, float confidence)
    {
        // Use the coordinates here
        Debug.Log($"Received: {coordinates}, Confidence: {confidence}");
        
        // Example: Move an object
        transform.position = coordinates;
    }
    
    void OnDestroy()
    {
        // Unsubscribe from events
        coordinateReceiver.OnCoordinatesReceived -= OnCoordinatesReceived;
    }
}
```

### Manual Coordinate Access

```csharp
// Get latest coordinates
Vector3 coords = coordinateReceiver.GetLatestCoordinates();
float confidence = coordinateReceiver.GetLatestConfidence();

// Check if there's new data
if (coordinateReceiver.HasNewData())
{
    // Process new coordinates
}
```

## Configuration

### Python Server Settings
- **Host**: localhost (change to your IP for remote connections)
- **Port**: 8888 (change if needed)
- **Update Rate**: ~10Hz (adjustable in the detection loop)

### Unity Client Settings
- **Server IP**: localhost (or IP of Python machine)
- **Server Port**: 8888 (must match Python server)
- **Auto Connect**: true (automatically connects on start)

### Coordinate System
- **Origin**: Camera coordinate system
- **Units**: Meters
- **X**: Left/Right (positive = right)
- **Y**: Up/Down (positive = up)
- **Z**: Forward/Back (positive = forward)

## Troubleshooting

### Connection Issues
1. Make sure Python script is running first
2. Check firewall settings
3. Verify IP address and port settings
4. Look for error messages in Unity Console

### No Coordinates Received
1. Check if object detection is working (green rectangle in Python window)
2. Verify confidence threshold settings
3. Ensure object is within detection range
4. Check Unity Console for parsing errors

### Performance Issues
1. Reduce update rate in Python script
2. Increase confidence threshold to filter noisy data
3. Use smoothing in CoordinateVisualizer
4. Check network latency

## Debug Information

Both scripts provide debug information:
- **Python**: Console output with coordinates and connection status
- **Unity**: OnGUI debug panels showing connection status and latest data

## Customization

### Adding More Data
Modify the `CoordinateData` class and JSON structure to include additional information like:
- Object type/class
- Bounding box dimensions
- Detection timestamp
- Camera parameters

### Multiple Objects
Extend the system to handle multiple detected objects by modifying the data structure and Unity parsing logic.

### Different Coordinate Systems
Apply transformations in Unity to convert from camera coordinates to your desired coordinate system.


