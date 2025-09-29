using System;
using UnityEngine;

// Handles parsing and data conversion for Universal Robot communication protocol.
// Contains all byte-level parsing methods and data transformation utilities.
public static class RobotDataParser
{
    #region Data Conversion Methods

    // Converts 4 bytes to a 32-bit integer in big-endian format.
    public static int BytesToInt32BigEndian(byte[] bytes, int offset)
    {
        if (BitConverter.IsLittleEndian)
        {
            return (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
        }
        else
        {
            return BitConverter.ToInt32(bytes, offset);
        }
    }

    // Converts 8 bytes to a 64-bit unsigned integer in big-endian format.
    public static ulong BytesToUInt64BigEndian(byte[] bytes, int offset)
    {
        if (BitConverter.IsLittleEndian)
        {
            return ((ulong)bytes[offset] << 56) | ((ulong)bytes[offset + 1] << 48) | 
                   ((ulong)bytes[offset + 2] << 40) | ((ulong)bytes[offset + 3] << 32) |
                   ((ulong)bytes[offset + 4] << 24) | ((ulong)bytes[offset + 5] << 16) | 
                   ((ulong)bytes[offset + 6] << 8) | bytes[offset + 7];
        }
        else
        {
            return BitConverter.ToUInt64(bytes, offset);
        }
    }

    // Converts 8 bytes to a double-precision floating-point number in big-endian format.
    public static double BytesToDoubleBigEndian(byte[] bytes, int offset)
    {
        if (BitConverter.IsLittleEndian)
        {
            byte[] reversed = new byte[8];
            for (int i = 0; i < 8; i++)
            {
                reversed[i] = bytes[offset + 7 - i];
            }
            return BitConverter.ToDouble(reversed, 0);
        }
        else
        {
            return BitConverter.ToDouble(bytes, offset);
        }
    }

    #endregion

    #region Robot Data Parsing Methods

    // Parses the main robot data packet and extracts relevant information.
    public static bool ParseRobotData(byte[] data, out RobotData robotData)
    {
        robotData = new RobotData();
        robotData.Initialize();
        
        try
        {
            if (data.Length < 5) return false; // Need at least message type + some data
            
            int offset = 0;
            
            // Read message type (1 byte)
            byte messageType = data[offset];
            offset++;
            
            if (messageType != 16) return false; // MESSAGE_TYPE_ROBOT_STATE
            
            // Parse sub-packages
            while (offset < data.Length)
            {
                if (offset + 5 > data.Length) break;
                
                // Read package size
                int packageSize = BytesToInt32BigEndian(data, offset);
                offset += 4;
                
                if (packageSize <= 0 || offset + packageSize - 4 > data.Length) break;
                
                // Read package type
                byte packageType = data[offset];
                offset++;
                
                // Parse based on package type
                switch (packageType)
                {
                    case 0: // ROBOT_MODE_DATA
                        ParseRobotModeData(data, offset, packageSize - 5, ref robotData);
                        break;
                    case 1: // JOINT_DATA
                        ParseJointData(data, offset, packageSize - 5, ref robotData);
                        break;
                    case 4: // CARTESIAN_INFO
                        ParseCartesianInfo(data, offset, packageSize - 5, ref robotData);
                        break;
                }
                
                offset += packageSize - 5;
            }
            
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"Error parsing robot data: {e.Message}");
            return false;
        }
    }

    // Parses robot mode data package.
    private static void ParseRobotModeData(byte[] data, int offset, int length, ref RobotData robotData)
    {
        if (length < 19) return;
        
        // Read timestamp (8 bytes)
        robotData.Timestamp = BytesToUInt64BigEndian(data, offset);
        offset += 8;
        
        // Read boolean flags
        robotData.IsRealRobotConnected = data[offset] != 0; offset++;
        robotData.IsRealRobotEnabled = data[offset] != 0; offset++;
        robotData.IsRobotPowerOn = data[offset] != 0; offset++;
        robotData.IsEmergencyStopped = data[offset] != 0; offset++;
        robotData.IsProtectiveStopped = data[offset] != 0; offset++;
        robotData.IsProgramRunning = data[offset] != 0; offset++;
        robotData.IsProgramPaused = data[offset] != 0; offset++;
        
        // Read robot mode (1 byte)
        byte robotModeByte = data[offset];
        offset++;
        
        // Convert robot mode to string
        robotData.RobotMode = GetRobotModeString(robotModeByte);
    }

    // Parses joint data package.
    private static void ParseJointData(byte[] data, int offset, int length, ref RobotData robotData)
    {
        if (length < 6 * 41) return; // 6 joints * 41 bytes per joint
        
        for (int i = 0; i < 6; i++)
        {
            // q_actual (8 bytes) - joint position in radians
            float q_actual = (float)BytesToDoubleBigEndian(data, offset);
            robotData.JointPositions[i] = q_actual * Mathf.Rad2Deg; // Convert to degrees
            offset += 8;
            
            // Skip other joint data for now
            offset += 33; // q_target, qd_actual, I_actual, V_actual, T_motor, T_micro, jointMode
        }
    }

    // Parses cartesian information package.
    private static void ParseCartesianInfo(byte[] data, int offset, int length, ref RobotData robotData)
    {
        if (length < 48) return; // 6 doubles for pose
        
        for (int i = 0; i < 6; i++)
        {
            robotData.ToolPose[i] = (float)BytesToDoubleBigEndian(data, offset);
            offset += 8;
        }
    }

    // Converts robot mode byte to human-readable string.
    private static string GetRobotModeString(byte mode)
    {
        switch (mode)
        {
            case 0: return "No Controller";
            case 1: return "Disconnected";
            case 2: return "Confirm Safety";
            case 3: return "Booting";
            case 4: return "Robot Ready";
            case 5: return "Idle";
            case 6: return "Backdrive";
            case 7: return "Running";
            case 8: return "Updating Firmware";
            default: return "Unknown";
        }
    }

    #endregion

    #region Data Structure

    // Structure to hold parsed robot data.
    [System.Serializable]
    public struct RobotData
    {
        public float[] JointPositions;      // Joint positions in degrees
        public float[] ToolPose;            // Tool pose [X, Y, Z, Rx, Ry, Rz]
        public string RobotMode;            // Current robot mode
        public bool IsProgramRunning;       // Whether program is running
        public bool IsProgramPaused;        // Whether program is paused
        public bool IsRealRobotConnected;   // Whether real robot is connected
        public bool IsRealRobotEnabled;     // Whether real robot is enabled
        public bool IsRobotPowerOn;         // Whether robot power is on
        public bool IsEmergencyStopped;     // Whether emergency stop is active
        public bool IsProtectiveStopped;    // Whether protective stop is active
        public ulong Timestamp;             // Message timestamp

        // Initialize the robot data structure with default values.
        public void Initialize()
        {
            JointPositions = new float[6];
            ToolPose = new float[6];
            RobotMode = "Unknown";
            IsProgramRunning = false;
            IsProgramPaused = false;
            IsRealRobotConnected = false;
            IsRealRobotEnabled = false;
            IsRobotPowerOn = false;
            IsEmergencyStopped = false;
            IsProtectiveStopped = false;
            Timestamp = 0;
        }
    }

    #endregion
}
