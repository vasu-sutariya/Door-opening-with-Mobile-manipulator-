using UnityEngine;
using System.Collections.Generic;
using System;

namespace Robots.UR16e
{
    public static class TrajectoryCalculator
    {
    
    public static List<UnityTrajControl.TrajectoryPoint> CalculateTrapezoidalJoint(float[] target, float[] current, float velocity, float acceleration)
    {
        List<UnityTrajControl.TrajectoryPoint> trajectoryList = new List<UnityTrajControl.TrajectoryPoint>();
        return trajectoryList;
    }

    public static List<UnityTrajControl.TrajectoryPoint> CalculateTrapezoidalJointBlend(float[] target, float[] current, float velocity, float acceleration, float blendRadius)
    {
        List<UnityTrajControl.TrajectoryPoint> trajectoryList = new List<UnityTrajControl.TrajectoryPoint>();
        return trajectoryList;
    }

    public static List<UnityTrajControl.TrajectoryPoint> CalculateCubicJoint(float[] target, float[] current, float velocity, float acceleration, float time)
    {

        List<UnityTrajControl.TrajectoryPoint> trajectoryList = new List<UnityTrajControl.TrajectoryPoint>();
        

            
        float[] angleChanges = new float[6];
        float maxDistance = 0f;
        
        for (int i = 0; i < 6; i++)
        {
            angleChanges[i] = ((target[i] - current[i] + 540) % 360) - 180;
            if (angleChanges[i] < 0.001f && angleChanges[i] > -0.001f)
            {
                angleChanges[i] = 0f;
            }
            float absDistance = Mathf.Abs(angleChanges[i]);
            maxDistance = Mathf.Max(maxDistance, absDistance);
        }
        
        int numSteps = Mathf.Max(10, Mathf.RoundToInt(time * 50)); // 50 Hz sampling rate
        float timeStep = time / numSteps;
        
        for (int step = 0; step <= numSteps; step++)
        {
            float currentTime = step * timeStep;
            float[] jointAngles = new float[6];
            
            for (int i = 0; i < 6; i++)
            {
                float angleDifference = angleChanges[i];
                jointAngles[i] = (float)(current[i] +
                    ((3 / Math.Pow(time, 2)) * angleDifference * (currentTime * currentTime)) +
                    ((-2 / Math.Pow(time, 3)) * angleDifference * Math.Pow(currentTime, 3)));
            }
            
            trajectoryList.Add(new UnityTrajControl.TrajectoryPoint(currentTime, jointAngles));
        }
        
        return trajectoryList;
    }

    public static List<UnityTrajControl.TrajectoryPoint> CalculateCubicJointBlend(float[] target, float[] current, float velocity, float acceleration, float blendRadius, float time)
    {
        List<UnityTrajControl.TrajectoryPoint> trajectoryList = new List<UnityTrajControl.TrajectoryPoint>();
        return trajectoryList;
    }   

    public static List<UnityTrajControl.TrajectoryPoint> CalculateCubicLinear(float[] target, float[] current, float velocity, float acceleration, float time)
    {
        List<UnityTrajControl.TrajectoryPoint> trajectoryList = new List<UnityTrajControl.TrajectoryPoint>();
        return trajectoryList;
    }

    public static List<UnityTrajControl.TrajectoryPoint> CalculateCubicLinearBlend(float[] target, float[] current, float velocity, float acceleration, float blendRadius, float time)
    {
        List<UnityTrajControl.TrajectoryPoint> trajectoryList = new List<UnityTrajControl.TrajectoryPoint>();
        return trajectoryList;
    }

    public static List<UnityTrajControl.TrajectoryPoint> CalculateTrapezoidalLinear(float[] target, float[] current, float velocity, float acceleration, float time)
    {
        List<UnityTrajControl.TrajectoryPoint> trajectoryList = new List<UnityTrajControl.TrajectoryPoint>();
        return trajectoryList;
    }

    public static List<UnityTrajControl.TrajectoryPoint> CalculateTrapezoidalLinearBlend(float[] target, float[] current, float velocity, float acceleration, float blendRadius, float time)
    {
        List<UnityTrajControl.TrajectoryPoint> trajectoryList = new List<UnityTrajControl.TrajectoryPoint>();
        return trajectoryList;
    }
        
        
        

}
}