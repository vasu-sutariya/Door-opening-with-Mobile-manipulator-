import pyrealsense2 as rs
import numpy as np
import cv2, os, time
from socket_server import CoordinateStreamServer

# ---------- Load reference assets ----------
tmpl_path = "handle_ref/template.png"
hist_path = "handle_ref/hsv_hist.npy"
assert os.path.exists(tmpl_path), f"Missing {tmpl_path} (run Step 4)"
assert os.path.exists(hist_path), f"Missing {hist_path} (run Step 4)"

template_bgr = cv2.imread(tmpl_path, cv2.IMREAD_COLOR)
template_gray = cv2.cvtColor(template_bgr, cv2.COLOR_BGR2GRAY)
template_h, template_w = template_gray.shape[:2]
hsv_hist = np.load(hist_path).astype("float32")
hsv_hist = hsv_hist / (hsv_hist.sum() + 1e-6)

# ---------- Start RealSense (align depth->color) ----------
pipe, cfg = rs.pipeline(), rs.config()
cfg.enable_stream(rs.stream.depth, 640, 480, rs.format.z16, 30)
cfg.enable_stream(rs.stream.color, 640, 480, rs.format.bgr8, 30)
profile = pipe.start(cfg)
align = rs.align(rs.stream.color)

# Helpers
def valid_depths(depth_frame, cx, cy, k=3, zmin=0.2, zmax=4.0):
    """Median of a (2k+1)x(2k+1) patch around (cx,cy), filtered."""
    h, w = depth_frame.get_height(), depth_frame.get_width()
    xs = range(max(0, cx-k), min(w, cx+k+1))
    ys = range(max(0, cy-k), min(h, cy+k+1))
    vals = []
    all_vals = []  # Store all depth values for debugging
    
    for y in ys:
        for x in xs:
            z = depth_frame.get_distance(x, y)
            all_vals.append(z)
            if zmin <= z <= zmax:
                vals.append(z)
    
    # Debug output
    if len(vals) == 0:
        print(f"DEBUG: No valid depths at ({cx},{cy}). All depths: {[f'{z:.3f}' for z in all_vals[:10]]}...")
        print(f"DEBUG: Depth range: {min(all_vals):.3f} to {max(all_vals):.3f}, valid range: {zmin} to {zmax}")
        return None
    
    # Robust median
    med = float(np.median(vals))
    # Optional mild outlier pruning & re-median
    inliers = [v for v in vals if abs(v - med) < 0.15]  # 15 cm tolerance
    if len(inliers) > 3:
        med = float(np.median(inliers))
    return med

def deproject(color_frame, px, py, depth_m):
    intr = color_frame.profile.as_video_stream_profile().intrinsics
    X, Y, Z = rs.rs2_deproject_pixel_to_point(intr, [float(px), float(py)], float(depth_m))
    return X, Y, Z  # meters, camera frame

def normalize01(im):
    im = im.astype("float32")
    mn, mx = im.min(), im.max()
    if mx - mn < 1e-6:
        return np.zeros_like(im, dtype="float32")
    return (im - mn) / (mx - mn)

scales = [0.85, 0.9, 0.95, 1.0, 1.05, 1.1]  # small multi-scale search
method = cv2.TM_CCOEFF_NORMED
alpha = 0.65  # weight for template vs color back-projection

fps_ts, fps_count = time.time(), 0
fps_val = 0.0

# ---------- Initialize socket server ----------
socket_server = CoordinateStreamServer(host="localhost", port=8888)
socket_server.start_server()
print("Socket server started. Unity can connect to localhost:8888")

try:
    frame_count = 0
    while True:
        frames = pipe.wait_for_frames()
        frames = align.process(frames)
        depth = frames.get_depth_frame()
        color = frames.get_color_frame()
        if not depth or not color:
            print("DEBUG: Missing depth or color frame")
            continue
            
        frame_count += 1
        # Debug depth stream every 30 frames
        if frame_count % 30 == 0:
            depth_array = np.asanyarray(depth.get_data())
            valid_pixels = np.sum(depth_array > 0)
            total_pixels = depth_array.size
            print(f"DEBUG: Frame {frame_count} - Valid depth pixels: {valid_pixels}/{total_pixels} ({100*valid_pixels/total_pixels:.1f}%)")

        color_bgr = np.asanyarray(color.get_data())
        gray = cv2.cvtColor(color_bgr, cv2.COLOR_BGR2GRAY)
        hsv = cv2.cvtColor(color_bgr, cv2.COLOR_BGR2HSV)

        # Color back-projection (H,S channels)
        backproj = cv2.calcBackProject([hsv],[0,1], hsv_hist, [0,180,0,256], scale=1)
        backproj = normalize01(backproj)

        # Multi-scale template matching
        best = None  # (score, (x,y,w,h), scale, tm_val, bp_mean)
        for s in scales:
            tw = max(8, int(template_w * s))
            th = max(8, int(template_h * s))
            tmpl_s = cv2.resize(template_gray, (tw, th), interpolation=cv2.INTER_AREA)
            res = cv2.matchTemplate(gray, tmpl_s, method)
            # Normalize response 0..1
            res_n = normalize01(res)
            _, maxVal, _, maxLoc = cv2.minMaxLoc(res_n)
            x, y = maxLoc
            # combine with back-projection mean inside candidate box
            bp_roi = backproj[y:y+th, x:x+tw]
            if bp_roi.size == 0:
                continue
            bp_mean = float(bp_roi.mean())
            score = alpha * float(maxVal) + (1 - alpha) * bp_mean
            if (best is None) or (score > best[0]):
                best = (score, (x, y, tw, th), s, float(maxVal), bp_mean)

        display = color_bgr.copy()
        xyz_text = "No depth"
        conf_text = ""
        if best is not None:
            score, (x, y, w, h), s_used, tm_val, bp_mean = best
            cx, cy = x + w//2, y + h//2

            # Depth median around center - try multiple approaches
            z = valid_depths(depth, cx, cy, k=3, zmin=0.1, zmax=5.0)  # Expanded range
            if z is None:
                # Try larger search area
                z = valid_depths(depth, cx, cy, k=5, zmin=0.1, zmax=5.0)
            if z is None:
                # Try even larger search area
                z = valid_depths(depth, cx, cy, k=7, zmin=0.1, zmax=5.0)
            if z is not None:
                X, Y, Z = deproject(color, cx, cy, z)
                xyz_text = f"X={X:.3f}m  Y={Y:.3f}m  Z={Z:.3f}m"
                
                # Send coordinates to Unity via socket
                socket_server.send_coordinates(X, Y, Z, score)
            conf_text = f"conf={score:.2f}  tm={tm_val:.2f}  bp={bp_mean:.2f}  scale={s_used:.2f}"

            # Draw rectangle and center
            cv2.rectangle(display, (x, y), (x+w, y+h), (0,255,0), 2)
            cv2.circle(display, (cx, cy), 3, (255,255,255), -1)

        # FPS
        fps_count += 1
        if time.time() - fps_ts >= 0.5:
            fps_val = fps_count / (time.time() - fps_ts)
            fps_ts = time.time(); fps_count = 0

        # HUD text
        cv2.putText(display, xyz_text, (12, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0,0,0), 3, cv2.LINE_AA)
        cv2.putText(display, xyz_text, (12, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (255,255,255), 1, cv2.LINE_AA)
        if conf_text:
            cv2.putText(display, conf_text, (12, 48), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (0,0,0), 3, cv2.LINE_AA)
            cv2.putText(display, conf_text, (12, 48), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (255,255,255), 1, cv2.LINE_AA)
        cv2.putText(display, f"{fps_val:.1f} FPS", (display.shape[1]-100, 24),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0,0,0), 3, cv2.LINE_AA)
        cv2.putText(display, f"{fps_val:.1f} FPS", (display.shape[1]-100, 24),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.6, (255,255,255), 1, cv2.LINE_AA)

        cv2.imshow("Handle detection (press 'p' to print, 'q' to quit)", display)
        
        # Show depth visualization for debugging
        if frame_count % 10 == 0:  # Every 10 frames
            depth_array = np.asanyarray(depth.get_data())
            depth_colormap = cv2.applyColorMap(cv2.convertScaleAbs(depth_array, alpha=0.03), cv2.COLORMAP_JET)
            cv2.imshow("Depth Map", depth_colormap)
        
        k = cv2.waitKey(1) & 0xFF
        if k == ord('p'):
            print(xyz_text)
        if k == ord('d'):  # Debug key
            depth_array = np.asanyarray(depth.get_data())
            print(f"Depth array shape: {depth_array.shape}")
            print(f"Depth range: {depth_array.min()} to {depth_array.max()}")
            print(f"Non-zero pixels: {np.sum(depth_array > 0)}")
        if k in (ord('q'), 27):
            break

finally:
    pipe.stop()
    cv2.destroyAllWindows()
    socket_server.stop_server()
    print("Socket server stopped")
