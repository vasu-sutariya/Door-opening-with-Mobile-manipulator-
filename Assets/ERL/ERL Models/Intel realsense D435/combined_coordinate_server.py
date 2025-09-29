import socket
import threading
import json
import time
from typing import Optional, Tuple, Dict, Any

class CombinedCoordinateServer:
    def __init__(self, host: str = "localhost", realsense_port: int = 8888, end_effector_port: int = 8889):
        self.host = host
        self.realsense_port = realsense_port
        self.end_effector_port = end_effector_port
        
        # RealSense server components
        self.realsense_server = None
        self.realsense_clients = []
        self.realsense_running = False
        
        # End Effector server components
        self.end_effector_server = None
        self.end_effector_clients = []
        self.end_effector_running = False
        
        # Data storage
        self.latest_realsense_data = None
        self.latest_end_effector_data = None
        self.lock = threading.Lock()
        
    def start_servers(self):
        """Start both RealSense and End Effector servers"""
        try:
            # Start RealSense server
            self.realsense_server = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
            self.realsense_server.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            self.realsense_server.bind((self.host, self.realsense_port))
            self.realsense_server.listen(5)
            self.realsense_running = True
            
            # Start End Effector server
            self.end_effector_server = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
            self.end_effector_server.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            self.end_effector_server.bind((self.host, self.end_effector_port))
            self.end_effector_server.listen(5)
            self.end_effector_running = True
            
            print(f"Combined Coordinate Server started:")
            print(f"  RealSense Server: {self.host}:{self.realsense_port}")
            print(f"  End Effector Server: {self.host}:{self.end_effector_port}")
            print("Waiting for Unity client connections...")
            
            # Start accepting connections for both servers
            realsense_thread = threading.Thread(target=self._accept_realsense_connections, daemon=True)
            end_effector_thread = threading.Thread(target=self._accept_end_effector_connections, daemon=True)
            
            realsense_thread.start()
            end_effector_thread.start()
            
        except Exception as e:
            print(f"Error starting combined servers: {e}")
            
    def _accept_realsense_connections(self):
        """Accept RealSense client connections"""
        while self.realsense_running:
            try:
                client_socket, address = self.realsense_server.accept()
                print(f"RealSense client connected from {address}")
                
                with self.lock:
                    self.realsense_clients.append(client_socket)
                    
                client_thread = threading.Thread(
                    target=self._handle_realsense_client, 
                    args=(client_socket, address), 
                    daemon=True
                )
                client_thread.start()
                
            except Exception as e:
                if self.realsense_running:
                    print(f"Error accepting RealSense connection: {e}")
                    
    def _accept_end_effector_connections(self):
        """Accept End Effector client connections"""
        while self.end_effector_running:
            try:
                client_socket, address = self.end_effector_server.accept()
                print(f"End Effector client connected from {address}")
                
                with self.lock:
                    self.end_effector_clients.append(client_socket)
                    
                client_thread = threading.Thread(
                    target=self._handle_end_effector_client, 
                    args=(client_socket, address), 
                    daemon=True
                )
                client_thread.start()
                
            except Exception as e:
                if self.end_effector_running:
                    print(f"Error accepting End Effector connection: {e}")
                    
    def _handle_realsense_client(self, client_socket: socket.socket, address: Tuple[str, int]):
        """Handle RealSense client connection"""
        try:
            while self.realsense_running:
                client_socket.send(b"ping\n")
                time.sleep(0.1)
                
        except Exception as e:
            print(f"RealSense client {address} disconnected: {e}")
        finally:
            with self.lock:
                if client_socket in self.realsense_clients:
                    self.realsense_clients.remove(client_socket)
            client_socket.close()
            
    def _handle_end_effector_client(self, client_socket: socket.socket, address: Tuple[str, int]):
        """Handle End Effector client connection"""
        try:
            while self.end_effector_running:
                client_socket.send(b"ping\n")
                time.sleep(0.1)
                
        except Exception as e:
            print(f"End Effector client {address} disconnected: {e}")
        finally:
            with self.lock:
                if client_socket in self.end_effector_clients:
                    self.end_effector_clients.remove(client_socket)
            client_socket.close()
            
    def send_realsense_coordinates(self, x: float, y: float, z: float, confidence: float = 0.0):
        """Send RealSense coordinates to all connected clients"""
        if not self.realsense_running or not self.realsense_clients:
            return
            
        data = {
            "type": "realsense_coordinates",
            "x": x,
            "y": y,
            "z": z,
            "confidence": confidence,
            "timestamp": time.time()
        }
        
        message = json.dumps(data) + "\n"
        message_bytes = message.encode('utf-8')
        
        with self.lock:
            self.latest_realsense_data = data
            
        disconnected_clients = []
        with self.lock:
            for client in self.realsense_clients:
                try:
                    client.send(message_bytes)
                except Exception as e:
                    print(f"Error sending RealSense data to client: {e}")
                    disconnected_clients.append(client)
                    
        with self.lock:
            for client in disconnected_clients:
                if client in self.realsense_clients:
                    self.realsense_clients.remove(client)
                    
    def receive_end_effector_data(self, data: Dict[str, Any]):
        """Receive end effector data from Unity"""
        if not self.end_effector_running:
            return
            
        with self.lock:
            self.latest_end_effector_data = data
            
        self._process_combined_data()
        
    def _process_combined_data(self):
        """Process both RealSense and End Effector data together"""
        try:
            realsense_data = self.latest_realsense_data
            end_effector_data = self.latest_end_effector_data
            
            if realsense_data and end_effector_data:
                print("=== COMBINED COORDINATE DATA ===")
                print(f"RealSense Object: ({realsense_data['x']:.3f}, {realsense_data['y']:.3f}, {realsense_data['z']:.3f})")
                print(f"End Effector: ({end_effector_data['x']:.3f}, {end_effector_data['y']:.3f}, {end_effector_data['z']:.3f})")
                
                # Calculate distance between object and end effector
                import math
                dx = realsense_data['x'] - end_effector_data['x']
                dy = realsense_data['y'] - end_effector_data['y']
                dz = realsense_data['z'] - end_effector_data['z']
                distance = math.sqrt(dx*dx + dy*dy + dz*dz)
                
                print(f"Distance: {distance:.3f}m")
                print("-" * 50)
                
                # You can add more processing here:
                # - Path planning
                # - Collision detection
                # - Control algorithms
                # - Data logging
                
        except Exception as e:
            print(f"Error processing combined data: {e}")
            
    def get_latest_realsense_data(self) -> Optional[Dict[str, Any]]:
        """Get latest RealSense data"""
        with self.lock:
            return self.latest_realsense_data
            
    def get_latest_end_effector_data(self) -> Optional[Dict[str, Any]]:
        """Get latest End Effector data"""
        with self.lock:
            return self.latest_end_effector_data
            
    def get_client_counts(self) -> Tuple[int, int]:
        """Get number of connected clients for each server"""
        with self.lock:
            return len(self.realsense_clients), len(self.end_effector_clients)
            
    def stop_servers(self):
        """Stop both servers and close all connections"""
        self.realsense_running = False
        self.end_effector_running = False
        
        # Close RealSense clients
        with self.lock:
            for client in self.realsense_clients:
                try:
                    client.close()
                except:
                    pass
            self.realsense_clients.clear()
            
        # Close End Effector clients
        with self.lock:
            for client in self.end_effector_clients:
                try:
                    client.close()
                except:
                    pass
            self.end_effector_clients.clear()
            
        # Close servers
        if self.realsense_server:
            try:
                self.realsense_server.close()
            except:
                pass
                
        if self.end_effector_server:
            try:
                self.end_effector_server.close()
            except:
                pass
                
        print("Combined Coordinate Servers stopped")

# Example usage
if __name__ == "__main__":
    server = CombinedCoordinateServer()
    
    try:
        server.start_servers()
        
        # Simulate RealSense data (replace with actual RealSense integration)
        import random
        while True:
            # Simulate RealSense coordinates
            x = random.uniform(-1.0, 1.0)
            y = random.uniform(-1.0, 1.0)
            z = random.uniform(0.5, 2.0)
            confidence = random.uniform(0.7, 1.0)
            
            server.send_realsense_coordinates(x, y, z, confidence)
            time.sleep(0.1)
            
    except KeyboardInterrupt:
        print("\nShutting down combined servers...")
    finally:
        server.stop_servers()


