using UnityEngine;
using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Collections.Generic;

namespace Robots.UR16e
{
[System.Serializable]
public class CoordinateData
{
    public string type;
    public float x;
    public float y;
    public float z;
    public float confidence;
    public double timestamp;
}

public class CoordinateReceiver : MonoBehaviour
{
    [Header("Connection Settings")]
    public string serverIP = "localhost";
    public int serverPort = 8888;
    public bool autoConnect = true;
    
    [Header("Robot References")]
    [Tooltip("UR16e Inverse Kinematics component to get end effector pose")]
    public InverseKinematics ur16eInverseKinematics;
    [Tooltip("Unity Encoder component to get joint angles")]
    public UnityEncoder unityEncoder;
    
    [Header("Debug")]
    public bool showDebugInfo = true;
    public bool logReceivedData = false;
    
    [Header("Latest Data")]
    [SerializeField] private Vector3 latestCoordinates = Vector3.zero;
    [SerializeField] private float latestConfidence = 0f;
    [SerializeField] private bool hasNewData = false;
    [SerializeField] private int connectionStatus = 0; // 0=disconnected, 1=connecting, 2=connected
    
    [Header("Handle Processing")]
    [SerializeField] private Vector3 handleCoordinates = Vector3.zero;
    [SerializeField] private Vector3 finalPosition = Vector3.zero;
    [SerializeField] private bool hasValidHandleData = false;
    
    // Socket connection
    private TcpClient client;
    private NetworkStream stream;
    private Thread receiveThread;
    private bool isConnected = false;
    private bool shouldStop = false;
    
    // Thread-safe data access
    private readonly object dataLock = new object();
    private Queue<CoordinateData> receivedDataQueue = new Queue<CoordinateData>();
    
    // Events
    public System.Action<Vector3, float> OnCoordinatesReceived;
    public System.Action<bool> OnConnectionStatusChanged;
    
    void Start()
    {
        if (autoConnect)
        {
            ConnectToServer();
        }
    }
    
    void Update()
    {
        // Process received data on main thread
        ProcessReceivedData();
    }
    
    public void ConnectToServer()
    {
        if (isConnected)
        {
            Debug.LogWarning("Already connected to server");
            return;
        }
        
        shouldStop = false;
        receiveThread = new Thread(ReceiveDataLoop);
        receiveThread.IsBackground = true;
        receiveThread.Start();
    }
    
    public void DisconnectFromServer()
    {
        shouldStop = true;
        isConnected = false;
        
        if (receiveThread != null && receiveThread.IsAlive)
        {
            receiveThread.Join(1000); // Wait up to 1 second
        }
        
        if (stream != null)
        {
            stream.Close();
            stream = null;
        }
        
        if (client != null)
        {
            client.Close();
            client = null;
        }
        
        UpdateConnectionStatus(0);
        Debug.Log("Disconnected from coordinate server");
    }
    
    private void ReceiveDataLoop()
    {
        try
        {
            UpdateConnectionStatus(1);
            
            if (showDebugInfo)
                Debug.Log($"Connecting to coordinate server at {serverIP}:{serverPort}");
            
            client = new TcpClient();
            client.Connect(serverIP, serverPort);
            stream = client.GetStream();
            isConnected = true;
            
            UpdateConnectionStatus(2);
            
            if (showDebugInfo)
                Debug.Log("Connected to coordinate server");
            
            byte[] buffer = new byte[1024];
            StringBuilder messageBuilder = new StringBuilder();
            
            while (!shouldStop && isConnected)
            {
                try
                {
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    if (bytesRead == 0)
                    {
                        // Connection closed by server
                        break;
                    }
                    
                    string data = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    messageBuilder.Append(data);
                    
                    // Process complete messages (ending with newline)
                    string fullMessage = messageBuilder.ToString();
                    string[] lines = fullMessage.Split('\n');
                    
                    // Keep the last incomplete line in the builder
                    messageBuilder.Clear();
                    if (!fullMessage.EndsWith("\n") && lines.Length > 0)
                    {
                        messageBuilder.Append(lines[lines.Length - 1]);
                        lines = lines[0..^1]; // Remove last incomplete line
                    }
                    
                    // Process each complete line
                    foreach (string line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line) || line == "ping")
                            continue;
                            
                        ProcessMessage(line);
                    }
                }
                catch (Exception e)
                {
                    if (!shouldStop)
                    {
                        Debug.LogError($"Error reading from server: {e.Message}");
                    }
                    break;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"Connection error: {e.Message}");
        }
        finally
        {
            isConnected = false;
            UpdateConnectionStatus(0);
        }
    }
    
    private void ProcessMessage(string message)
    {
        try
        {
            CoordinateData data = JsonUtility.FromJson<CoordinateData>(message);
            
            if (data.type == "coordinates")
            {
                lock (dataLock)
                {
                    receivedDataQueue.Enqueue(data);
                }
                
                if (logReceivedData)
                {
                    Debug.Log($"Received coordinates: X={data.x:F3}, Y={data.y:F3}, Z={data.z:F3}, Conf={data.confidence:F3}");
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Failed to parse message: {message}. Error: {e.Message}");
        }
    }
    
    private void ProcessReceivedData()
    {
        lock (dataLock)
        {
            while (receivedDataQueue.Count > 0)
            {
                CoordinateData data = receivedDataQueue.Dequeue();
                
                // Update latest data
                latestCoordinates = new Vector3(data.x, data.y, data.z);
                latestConfidence = data.confidence;
                hasNewData = true;
                
                // Process handle coordinates
                ProcessHandleCoordinates(latestCoordinates);
                
                // Trigger event
                OnCoordinatesReceived?.Invoke(latestCoordinates, latestConfidence);
            }
        }
    }
    
    private void ProcessHandleCoordinates(Vector3 handleCoords)
    {
        // Check if we have valid robot references
        if (ur16eInverseKinematics == null || unityEncoder == null)
        {
            Debug.LogWarning("UR16eInverseKinematics or UnityEncoder references not set!");
            hasValidHandleData = false;
            return;
        }
        
        try
        {
            // Step 1: Get handle coordinates
            handleCoordinates = handleCoords;
            
            // Step 2: Get end effector transform from UR16eInverseKinematics
            float[] jointAngles = unityEncoder.GetUnityAngles();
            var endEffectorPose = ur16eInverseKinematics.GetEndEffectorPose(jointAngles);
            
            // Step 3: Convert end effector pose to transform using PoseToTransform
            Matrix4x4 endEffectorTransform = AngleConvert.PoseToTransform(
                endEffectorPose.position.x, 
                endEffectorPose.position.y, 
                endEffectorPose.position.z,
                endEffectorPose.rotation.x, 
                endEffectorPose.rotation.y, 
                endEffectorPose.rotation.z
            );

            var x = endEffectorPose.position.x;
            var y = endEffectorPose.position.y;
            var z = endEffectorPose.position.z;


            
            // Step 4: Apply appropriate rotation to handle coordinates and add to end effector transform
            // Create a transform for the handle coordinates with appropriate rotation
            // Assuming handle coordinates are in camera frame, we need to transform them to robot base frame
            Matrix4x4 handleTransform = AngleConvert.PoseToTransform(
                handleCoordinates.x, 
                handleCoordinates.y, 
                handleCoordinates.z,
                0, 0, 90  // No rotation for handle coordinates initially
            );
            



            // Combine end effector transform with handle transform
            Matrix4x4 finalTransform = endEffectorTransform * handleTransform;
            
            // Step 5: Extract final position from combined transform
            finalPosition = new Vector3(
                endEffectorPose.position.x + handleCoordinates.z - 0.208f, 
                endEffectorPose.position.y - handleCoordinates.x, 
                endEffectorPose.position.z - handleCoordinates.y + 0.14f
            );
            
            hasValidHandleData = true;
            
            if (showDebugInfo)
            {
                Debug.Log($"Handle Processing - Handle Coords: {handleCoordinates}, EE Coords : {x}, {y}, {z},  Final Position: {finalPosition}");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Error processing handle coordinates: {e.Message}");
            hasValidHandleData = false;
        }
    }
    
    private void UpdateConnectionStatus(int status)
    {
        connectionStatus = status;
        OnConnectionStatusChanged?.Invoke(status == 2);
    }
    
    // Public getters for latest data
    public Vector3 GetLatestCoordinates()
    {
        return latestCoordinates;
    }
    
    public float GetLatestConfidence()
    {
        return latestConfidence;
    }
    
    public bool HasNewData()
    {
        bool newData = hasNewData;
        hasNewData = false; // Reset flag after reading
        return newData;
    }
    
    public bool IsConnected()
    {
        return isConnected;
    }
    
    public int GetConnectionStatus()
    {
        return connectionStatus; // 0=disconnected, 1=connecting, 2=connected
    }
    
    // Public getters for handle processing data
    public Vector3 GetHandleCoordinates()
    {
        return handleCoordinates;
    }
    
    public Vector3 GetFinalPosition()
    {
        return finalPosition;
    }
    
    public bool HasValidHandleData()
    {
        return hasValidHandleData;
    }
    
    void OnApplicationQuit()
    {
        DisconnectFromServer();
    }
    
    void OnDestroy()
    {
        DisconnectFromServer();
    }
    
    // Debug GUI (only in editor)
    void OnGUI()
    {
        if (!showDebugInfo) return;
        
        GUILayout.BeginArea(new Rect(10, 10, 300, 200));
        GUILayout.Label("Coordinate Receiver Status", GUI.skin.box);
        
        string statusText = connectionStatus switch
        {
            0 => "Disconnected",
            1 => "Connecting...",
            2 => "Connected",
            _ => "Unknown"
        };
        
        GUILayout.Label($"Status: {statusText}");
        GUILayout.Label($"Latest Coordinates: {latestCoordinates}");
        GUILayout.Label($"Confidence: {latestConfidence:F3}");
        GUILayout.Label($"Has New Data: {hasNewData}");
        
        GUILayout.Space(10);
        GUILayout.Label("Handle Processing", GUI.skin.box);
        GUILayout.Label($"Handle Coordinates: {handleCoordinates}");
        GUILayout.Label($"Final Position: {finalPosition}");
        GUILayout.Label($"Has Valid Handle Data: {hasValidHandleData}");
        
        if (GUILayout.Button(isConnected ? "Disconnect" : "Connect"))
        {
            if (isConnected)
                DisconnectFromServer();
            else
                ConnectToServer();
        }
        
        GUILayout.EndArea();
    }
}
}
