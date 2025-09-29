using UnityEngine;
using System.Collections.Generic;
using System.Collections;


namespace Robots.UR16e
{




public class UnityTrajControl : MonoBehaviour
{
    public UnityRobotManager robotManager;
    public UnityJointController jointController;
    
    [System.Serializable]
    public class TrajectoryPoint
    {
        public float timeStep;
        public float[] jointAngles;
        
        public TrajectoryPoint(float time, float[] angles)
        {
            timeStep = time;
            jointAngles = new float[6];
            for (int i = 0; i < 6 && i < angles.Length; i++)
            {
                jointAngles[i] = angles[i];
            }
        }
    }
    
    public List<TrajectoryPoint> trajectoryList = new List<TrajectoryPoint>();
    private bool isExecutingTrajectory = false;
    private int currentTrajectoryIndex = 0;
    private float trajectoryStartTime;
    private float lastExecutionTime;

    void Start()
    {
        float[] targetAngles = { 0f, -90f, -90f, -90f, 0f, 0f };
        MoveJ(targetAngles, 30f, 60f, 0f, 2f, 2);
    }

    void Update()
    {
        if (isExecutingTrajectory && trajectoryList.Count > 0)
        {
            ExecuteTrajectory();
        }
    }
    
    private void ExecuteTrajectory()
    {
        if (currentTrajectoryIndex >= trajectoryList.Count)
        {
            StopTrajectoryExecution();
            return;
        }
        
        TrajectoryPoint currentPoint = trajectoryList[currentTrajectoryIndex];
        float elapsedTime = Time.time - trajectoryStartTime;
        
        if (elapsedTime >= currentPoint.timeStep)
        {
            jointController.ChangeUnityTargetAngles(currentPoint.jointAngles);
            currentTrajectoryIndex++;
            lastExecutionTime = Time.time;
        }
    }
    
    public void StartTrajectoryExecution()
    {
        if (trajectoryList.Count > 0)
        {
            isExecutingTrajectory = true;
            currentTrajectoryIndex = 0;
            trajectoryStartTime = Time.time;
            lastExecutionTime = Time.time;
            Debug.Log($"Starting trajectory execution with {trajectoryList.Count} points");
        }
        else
        {
            Debug.LogWarning("No trajectory points available for execution");
        }
    }
    
    public void StopTrajectoryExecution()
    {
        isExecutingTrajectory = false;
        currentTrajectoryIndex = 0;
        trajectoryList.Clear();
        Debug.Log("Trajectory execution stopped and list cleared");
    }
    
    public void ClearTrajectory()
    {
        trajectoryList.Clear();
        StopTrajectoryExecution();
        Debug.Log("Trajectory cleared");
    }
    
    public void AddTrajectoryPoint(float timeStep, float[] jointAngles)
    {
        trajectoryList.Add(new TrajectoryPoint(timeStep, jointAngles));
        Debug.Log($"Added trajectory point: Time={timeStep}, Joints=[{string.Join(", ", jointAngles)}]");
    }



















    public void MoveJ(float[] target, float velocity = -1f, float acceleration = -1f, float blendRadius = -1f, float time = -1f, int sendToRobot = 0)
    {
        Debug.Log($"MoveJ: {string.Join(", ", target)}, {velocity}, {acceleration}, {blendRadius}, {time}");     
        
        if (sendToRobot == 0 || sendToRobot == 2)
        {
            robotManager.SendMoveJCommand(target, acceleration, velocity, time, blendRadius);
        }

        float[] current = robotManager.GetJointPositions();

        if (sendToRobot == 1 || sendToRobot == 2)
        {
            if (time == 0f)
            {
                if (blendRadius == 0f)
                {
                    trajectoryList = TrajectoryCalculator.CalculateTrapezoidalJoint(target, current, velocity, acceleration);
                }
                else
                {
                    trajectoryList = TrajectoryCalculator.CalculateTrapezoidalJointBlend(target, current, velocity, acceleration, blendRadius);
                }
            }
            else
            {
                if (blendRadius == 0f)
                {
                    trajectoryList = TrajectoryCalculator.CalculateCubicJoint(target, current, velocity, acceleration, time);
                }
                else
                {
                    trajectoryList = TrajectoryCalculator.CalculateCubicJointBlend(target, current, velocity, acceleration, blendRadius, time);
                }
            }
            
            StartTrajectoryExecution();
        }
        
    }

    public void MoveL(float[] target, float velocity = -1f, float acceleration = -1f, float blendRadius = -1f, float time = -1f, int sendToRobot = 0)
    {
        Debug.Log($"MoveL: {string.Join(", ", target)}, {velocity}, {acceleration}, {blendRadius}, {time}");
    
        if (sendToRobot == 0 || sendToRobot == 2)
        {
            robotManager.SendMoveLCommand(target, acceleration, velocity, time, blendRadius);
        }

        


        if (sendToRobot == 1 || sendToRobot == 2)
        {
            float[] current = robotManager.GetJointPositions();
            
            if (time == 0f)
            {
                if (blendRadius == 0f)
                {
                    trajectoryList = TrajectoryCalculator.CalculateTrapezoidalLinear(target, current, velocity, acceleration, time);
                }
                else
                {
                    trajectoryList = TrajectoryCalculator.CalculateTrapezoidalLinearBlend(target, current, velocity, acceleration, blendRadius, time);
                }
            }
            else
            {
                if (blendRadius == 0f)
                {
                    trajectoryList = TrajectoryCalculator.CalculateCubicLinear(target, current, velocity, acceleration, time);
                }
                else
                {
                    trajectoryList = TrajectoryCalculator.CalculateCubicLinearBlend(target, current, velocity, acceleration, blendRadius, time);
                }
            }
            
            StartTrajectoryExecution();
        }
    }
}




    
}