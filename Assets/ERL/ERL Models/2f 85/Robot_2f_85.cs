using UnityEngine;
using System.Net.Sockets;
using System.Text;

public class Robot_2f_85 : MonoBehaviour
{ 
    
    [Header("Gripper Settings")]
    public int gripperSpeed = 255;
    public int gripperForce = 255;


    [Header("Robot Connection Settings")]
    public string robotIP = "192.168.12.100";
    public int gripperPort = 63352;    
    private TcpClient gripperClient;
    private NetworkStream gripperStream;
    private bool isGripperConnected = false;

    void Start()
    {
        ConnectToGripper();
    }

    public void ConnectToGripper()
    {
        try
        {
            Debug.Log($"Attempting to connect to UR10 gripper port at {robotIP}:{gripperPort}");
            gripperClient = new TcpClient();
            gripperClient.Connect(robotIP, gripperPort);
            gripperStream = gripperClient.GetStream();
            isGripperConnected = true;
            Debug.Log($"Attempting to connect to UR10 gripper port at {robotIP}:{gripperPort}");
        }
        catch (SocketException e)
        {
            Debug.LogError($"Gripper port connection error: {e.Message}");
        }
    }

       // Send raw command directly to gripper
    public void SendGripperCommand(string command)
    {
        if (!isGripperConnected || gripperStream == null)
        {
            Debug.LogWarning("Gripper connection not available");
            return;
        }

        try
        {
            // Send the command directly to gripper (like Python script does)
            string formattedCommand = command + "\n";
            Debug.Log($"Sending gripper command: {formattedCommand}");
            byte[] commandBytes = Encoding.UTF8.GetBytes(formattedCommand);
            
            gripperStream.Write(commandBytes, 0, commandBytes.Length);
            gripperStream.Flush(); // Ensure data is sent immediately
            
            Debug.Log("Successfully sent command to gripper");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Error sending command to gripper: {e.Message}");
        }
    }

    // Activate the gripper
    public void SetGripperActivate()
    {
        // Send activation commands directly to gripper (like Python script)
        SendGripperCommand("SET ACT 1");
        System.Threading.Thread.Sleep(100); // Wait 100ms
        SendGripperCommand("SET SPE 50");
        System.Threading.Thread.Sleep(100); // Wait 100ms  
        SendGripperCommand("SET FOR 255");
    }

    // Set gripper position (0-255)
    public void SetGripperPosition(int position)
    { 
        position = Mathf.Clamp(position, 0, 255);
        SendGripperCommand($"SET POS {position}");
    }

    // Set gripper force (0-255)
    public void SetGripperForce(int force)
    { 
        force = Mathf.Clamp(force, 0, 255);
        SendGripperCommand($"SET FOR {force}");
    }
            
    // Set gripper speed (0-255)
    public void SetGripperSpeed(int speed)
    {
        speed = Mathf.Clamp(speed, 0, 255);
        SendGripperCommand($"SET SPE {speed}");
    }

 

    // Set gripper stroke in mm (0-85mm)
    public void SetGripperStroke(float stroke)
    {
        // Convert stroke (0-85mm) to gripper position (0-255)
        int position = Mathf.RoundToInt((stroke / 85.0f) * 255.0f);
        SetGripperPosition(position);
    }
}