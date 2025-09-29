#!/usr/bin/env python3
"""
Make trapezoidal-velocity graphs for 6 joints moving from
[0,0,0,0,0,0] to [90,-90,-90,-90,0,0] with vmax=90 deg/s, amax=90 deg/s^2.

It generates synchronized trajectories so all joints start and end together,
then plots position, velocity, and acceleration.
"""

import numpy as np
import matplotlib.pyplot as plt
from math import copysign, sqrt

# ---- Parameters ----
q0 = np.array([0, 0, 0, 0, 0, 0], dtype=float)
qf = np.array([90, -90, -90, -90, 0, 0], dtype=float)  # deg
vmax = 90.0   # deg/s
amax = 90.0   # deg/s^2
dt = 0.01     # s

# ---- Core helpers ----
def trap_time(distance, vmax, amax):
    """Return (T_total, t_acc, t_flat, t_dec) for a 1D trapezoidal/triangular move."""
    d = abs(distance)
    if d == 0.0:
        return 0.0, 0.0, 0.0, 0.0
    t_acc = vmax / amax
    s_acc = 0.5 * amax * t_acc**2
    if 2*s_acc >= d:
        # triangular (peak velocity below vmax)
        t_acc = sqrt(d/amax)
        return 2*t_acc, t_acc, 0.0, t_acc
    else:
        s_flat = d - 2*s_acc
        t_flat = s_flat / vmax
        return 2*t_acc + t_flat, t_acc, t_flat, t_acc

def trap_profile(distance, vmax, amax, T_target=None, dt=0.01):
    """
    Generate time t, displacement q, velocity v, acceleration a for a 1D move
    with trapezoidal/triangular profile. If T_target is given, reduce vmax (<= vmax)
    so the total duration equals T_target (synchronization).
    """
    d = abs(distance)
    sgn = 0.0 if d == 0 else copysign(1.0, distance)

    # Zero-distance move: still return arrays matching T_target if provided
    if d == 0 and T_target is not None:
        n = int(np.round(T_target/dt)) + 1
        t = np.linspace(0.0, T_target, n)
        z = np.zeros_like(t)
        return t, z, z, z
    if d == 0:
        return np.array([0.0]), np.array([0.0]), np.array([0.0]), np.array([0.0])

    def T_of_v(v):
        T, *_ = trap_time(d, v, amax)
        return T

    if T_target is not None:
        T_min, *_ = trap_time(d, vmax, amax)
        if T_target < T_min - 1e-9:
            Veff = vmax  # can't stretch shorter than minimal time
        else:
            # binary-search Veff in (0, vmax] so T_of_v(Veff) ~= T_target
            lo, hi = 1e-9, vmax
            for _ in range(80):
                mid = 0.5*(lo+hi)
                if T_of_v(mid) > T_target:
                    lo = mid
                else:
                    hi = mid
            Veff = hi
    else:
        Veff = vmax

    # Build timeline
    T_total, t_acc, t_flat, t_dec = trap_time(d, Veff, amax)
    T_final = T_target if T_target is not None else T_total
    n = int(np.round(T_final/dt)) + 1
    t = np.linspace(0.0, T_final, n)

    a = np.zeros_like(t)
    v = np.zeros_like(t)
    q = np.zeros_like(t)

    for i, ti in enumerate(t):
        if ti <= t_acc:
            ai = amax
            vi = ai * ti
            qi = 0.5 * ai * ti**2
        elif ti <= t_acc + t_flat:
            ai = 0.0
            vi = Veff
            qi = 0.5 * amax * t_acc**2 + Veff * (ti - t_acc)
        else:
            td = ti - (t_acc + t_flat)
            ai = -amax
            vi = Veff - amax * td
            qi = 0.5 * amax * t_acc**2 + Veff * t_flat + Veff * td - 0.5 * amax * td**2
        a[i] = ai * sgn
        v[i] = vi * sgn
        q[i] = qi * sgn

    q[-1] = distance
    v[-1] = 0.0
    a[-1] = 0.0
    return t, q, v, a

def synchronized_trajectory(q0, qf, vmax, amax, dt=0.01):
    """Return common time t and per-joint matrices Q, V, A (shape NxJ)."""
    q0 = np.asarray(q0, dtype=float)
    qf = np.asarray(qf, dtype=float)
    d = qf - q0
    # minimal times per joint
    Tmins = [trap_time(abs(di), vmax, amax)[0] for di in d]
    T_sync = max(Tmins)

    t = None
    Qs, Vs, As = [], [], []
    for j, dj in enumerate(d):
        tj, qj, vj, aj = trap_profile(dj, vmax, amax, T_target=T_sync, dt=dt)
        if t is None:
            t = tj
        Qs.append(qj + q0[j])
        Vs.append(vj)
        As.append(aj)

    Q = np.vstack(Qs).T
    V = np.vstack(Vs).T
    A = np.vstack(As).T
    return t, Q, V, A

# ---- Generate and plot ----
t, Q, V, A = synchronized_trajectory(q0, qf, vmax, amax, dt)

plt.figure()
for j in range(Q.shape[1]):
    plt.plot(t, Q[:, j], label=f"Joint {j+1}")
plt.xlabel("Time [s]")
plt.ylabel("Position [deg]")
plt.title("Joint Positions (Trapezoidal Velocity, Synchronized)")
plt.legend()
plt.grid(True, linestyle="--", linewidth=0.5, alpha=0.5)
plt.tight_layout()

plt.figure()
for j in range(V.shape[1]):
    plt.plot(t, V[:, j], label=f"Joint {j+1}")
plt.xlabel("Time [s]")
plt.ylabel("Velocity [deg/s]")
plt.title("Joint Velocities (Trapezoidal, Synchronized)")
plt.legend()
plt.grid(True, linestyle="--", linewidth=0.5, alpha=0.5)
plt.tight_layout()

plt.figure()
for j in range(A.shape[1]):
    plt.plot(t, A[:, j], label=f"Joint {j+1}")
plt.xlabel("Time [s]")
plt.ylabel("Acceleration [deg/s²]")
plt.title("Joint Accelerations (Trapezoidal, Synchronized)")
plt.legend()
plt.grid(True, linestyle="--", linewidth=0.5, alpha=0.5)
plt.tight_layout()

plt.show()
