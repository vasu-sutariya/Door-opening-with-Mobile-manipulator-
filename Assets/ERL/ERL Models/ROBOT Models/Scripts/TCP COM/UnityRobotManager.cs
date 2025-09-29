using UnityEngine;
using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public class UnityRobotManager : MonoBehaviour
{
    [Header("Robot Connection Settings")]
    public string robotIP = "192.168.12.100";
    public int dataPort = 30002;    // For reading robot state
    public int commandPort = 30003; // For sending commands

    [Header("Debug")]
    public bool showDebugInfo = true;
    
    // Data reading connection (robot state port)
    private TcpClient dataClient;
    private NetworkStream dataStream;
    private Thread dataThread;
    private bool isDataConnected = false;
    private bool shouldStopData = false;
    
    // Command sending connection (robot command port)
    private TcpClient commandClient;
    private NetworkStream commandStream;
    private bool isCommandConnected = false;
    
    // Data storage
    private RobotDataParser.RobotData robotData = new RobotDataParser.RobotData();
    
    // Thread-safe data access
    private readonly object dataLock = new object();
    private bool hasNewData = false;

    void Start()
    {
        robotData.Initialize();
        ConnectToRobot();
    }

    void Update()
    {
        // Process new data on main thread
        if (hasNewData)
        {
            ProcessNewData();
            hasNewData = false;
        }
    }

    public void ConnectToRobot()
    {
        // Connect to data port (robot state)
        ConnectToDataPort();
        
        // Connect to command port (robot commands)
        ConnectToCommandPort();
    }

    private void ConnectToDataPort()
    {
        try
        {
            Debug.Log($"Attempting to connect to robot data port at {robotIP}:{dataPort}");
            dataClient = new TcpClient();
            dataClient.Connect(robotIP, dataPort);
            dataStream = dataClient.GetStream();
            isDataConnected = true;
            
            Debug.Log("Successfully connected to robot data port");
            
            // Start data reading thread
            shouldStopData = false;
            dataThread = new Thread(ReadRobotData);
            dataThread.Start();
        }
        catch (SocketException e)
        {
            Debug.LogError($"Data port connection error: {e.Message}");
        }
    }

    private void ConnectToCommandPort()
    {
        try
        {
            Debug.Log($"Attempting to connect to robot command port at {robotIP}:{commandPort}");
            commandClient = new TcpClient();
            commandClient.Connect(robotIP, commandPort);
            commandStream = commandClient.GetStream();
            isCommandConnected = true;
            
            Debug.Log("Successfully connected to robot command port");
        }
        catch (SocketException e)
        {
            Debug.LogError($"Command port connection error: {e.Message}");
        }
    }

    public void DisconnectFromRobot()
    {
        // Stop data reading
        shouldStopData = true;
        isDataConnected = false;
        
        if (dataThread != null && dataThread.IsAlive)
        {
            dataThread.Join(1000); // Wait up to 1 second for thread to stop
        }
        
        // Close data connection
        if (dataStream != null) dataStream.Close();
        if (dataClient != null) dataClient.Close();
        
        // Close command connection
        if (commandStream != null) commandStream.Close();
        if (commandClient != null) commandClient.Close();
        
            
        Debug.Log("Disconnected from robot");
    }

    // Command sending methods
    public void SendMoveJCommand(float[] jointPositions, float acceleration, float velocity, float t = 0f, float r = 0f)
    {

        Debug.Log("Sending movej command: " + string.Join(", ", jointPositions));
        // Normalize joint angles to be within -180 and 180 degrees
        float[] normalizedJoints = new float[6];
        for (int i = 0; i < 6; i++)
        {
            float angle = jointPositions[i];
            angle = ((angle + 180f) % 360f + 360f) % 360f - 180f;
            normalizedJoints[i] = angle;
        }
        jointPositions = normalizedJoints;
        Debug.Log("Normalized joint positions: " + string.Join(", ", jointPositions));

        if (!isCommandConnected || commandStream == null) 
        {
            Debug.LogWarning("Command connection not available");
            return;
        }

        try
        {
            // Convert degrees to radians
            float[] jointPositionsRad = new float[6];
            for (int i = 0; i < 6; i++)
            {
                jointPositionsRad[i] = jointPositions[i] * Mathf.Deg2Rad;
            }
            
            string moveCommand = $"movej([{string.Join(", ", jointPositionsRad)}], a={acceleration}, v={velocity}, t={t}, r={r})\n";
            byte[] commandBytes = Encoding.UTF8.GetBytes(moveCommand);
            commandStream.Write(commandBytes, 0, commandBytes.Length);
            
            Debug.Log($"Sent movej command: {moveCommand}");
        }
        catch (Exception e)
        {
            Debug.LogError($"Error sending movej command: {e.Message}");
        }
    }

    public void SendServoJCommand(float[] jointPositions, float lookaheadTime = 0.1f, int gain = 300)
    {
        

        try
        {
            // Convert degrees to radians
            float[] jointPositionsRad = new float[6];
            for (int i = 0; i < 6; i++)
            {
                jointPositionsRad[i] = jointPositions[i] * Mathf.Deg2Rad;
            }
            
            string servojCommand = $"servoj([{string.Join(", ", jointPositionsRad)}], 0, 0, 0.008, {lookaheadTime}, {gain})\n";
            byte[] commandBytes = Encoding.UTF8.GetBytes(servojCommand);
            commandStream.Write(commandBytes, 0, commandBytes.Length);
            
            //Debug.Log($"Sent servoj command: {servojCommand}");
        }
        catch (Exception e)
        {
            Debug.LogError($"Error sending servoj command: {e.Message}");
        }
    }

    public void SendMoveLCommand(float[] pose, float acceleration, float velocity, float t = 0f, float r = 0f)
    {
       
        if (!isCommandConnected || commandStream == null)
        {
            Debug.LogWarning("Command connection not available");
            return;
        }

        try
        {
            // Convert position from mm to meters and rotation from degrees to radians
            float[] poseMeters = new float[6];
            poseMeters[0] = pose[0] ; // X (mm to m)
            poseMeters[1] = pose[1] ; // Y (mm to m)
            poseMeters[2] = pose[2] ; // Z (mm to m)
            poseMeters[3] = pose[3] ; // Rx (deg to rad)
            poseMeters[4] = pose[4] ; // Ry (deg to rad)
            poseMeters[5] = pose[5] ; // Rz (deg to rad)

            string poseString = $"p[{string.Join(", ", poseMeters)}]";
            string moveCommand = $"movel({poseString}, a={acceleration}, v={velocity}, t={t}, r={r})\n";
            byte[] commandBytes = Encoding.UTF8.GetBytes(moveCommand);
            commandStream.Write(commandBytes, 0, commandBytes.Length);

            Debug.Log($"Sent movel command: {moveCommand}");
        }
        catch (Exception e)
        {
            Debug.LogError($"Error sending movel command: {e.Message}");
        }
    }


    private void ReadRobotData()
    {
        while (!shouldStopData && isDataConnected)
        {
            try
            {
                // Read message size (4 bytes)
                byte[] sizeBuffer = new byte[4];
                int bytesRead = dataStream.Read(sizeBuffer, 0, 4);
                if (bytesRead != 4)
                {
                    Debug.LogWarning("Failed to read message size");
                    continue;
                }
                
                int messageSize = RobotDataParser.BytesToInt32BigEndian(sizeBuffer, 0);
                if (messageSize <= 0 || messageSize > 10000) // Sanity check
                {
                    Debug.LogWarning($"Invalid message size: {messageSize}");
                    continue;
                }
                
                // Read complete message
                byte[] messageBuffer = new byte[messageSize - 4]; // Subtract the 4 bytes we already read
                bytesRead = 0;
                int totalBytesRead = 0;
                
                while (totalBytesRead < messageBuffer.Length)
                {
                    bytesRead = dataStream.Read(messageBuffer, totalBytesRead, messageBuffer.Length - totalBytesRead);
                    if (bytesRead == 0) break; // Connection closed
                    totalBytesRead += bytesRead;
                }
                
                if (totalBytesRead == messageBuffer.Length)
                {
                    if (RobotDataParser.ParseRobotData(messageBuffer, out RobotDataParser.RobotData newRobotData))
                    {
                        lock (dataLock)
                        {
                            robotData = newRobotData;
                            hasNewData = true;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Error reading robot data: {e.Message}");
                isDataConnected = false;
                break;
            }
        }
    }


    private void ProcessNewData()
    {
        // Process new robot data on main thread
        if (showDebugInfo)
        {
            Debug.Log($"Joint Angles: [{string.Join(", ", robotData.JointPositions)}]");
            Debug.Log($"Tool Pose: [{string.Join(", ", robotData.ToolPose)}]");
            Debug.Log($"Robot Mode: {robotData.RobotMode}, Program Running: {robotData.IsProgramRunning}");
        }
    }

    void OnDestroy()
    {
        DisconnectFromRobot();
    }

    void OnApplicationQuit()
    {
        DisconnectFromRobot();
    }

    // Public methods for external access
    public float[] GetJointPositions()
    {
        lock (dataLock)
        {
            return (float[])robotData.JointPositions.Clone();
        }
    }

    public float[] GetToolPose()
    {
        lock (dataLock)
        {
            return (float[])robotData.ToolPose.Clone();
        }
    }

    public string GetRobotMode()
    {
        lock (dataLock)
        {
            return robotData.RobotMode;
        }
    }

    public bool IsProgramRunning()
    {
        lock (dataLock)
        {
            return robotData.IsProgramRunning;
        }
    }

    public bool IsDataConnected()
    {
        return isDataConnected;
    }

    public bool IsCommandConnected()
    {
        return isCommandConnected;
    }

 

    // Send URScript string directly to robot
    public void SendURScript(string script)
    {
        if (!isCommandConnected || commandStream == null)
        {
            Debug.LogWarning("Command connection not available");
            return;
        }

        try
        {
            // Send the script as a single command with proper formatting
            string formattedScript = script + "\n";
            byte[] scriptBytes = Encoding.UTF8.GetBytes(formattedScript);
            
            commandStream.Write(scriptBytes, 0, scriptBytes.Length);
            commandStream.Flush(); // Ensure data is sent immediately
            
            Debug.Log("Successfully sent URScript");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Error sending URScript: {e.Message}");
        }
    }
} 