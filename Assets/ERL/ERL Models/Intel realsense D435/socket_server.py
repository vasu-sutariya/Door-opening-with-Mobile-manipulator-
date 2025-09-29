import socket
import threading
import json
import time
from typing import Optional, Tuple

class CoordinateStreamServer:
    def __init__(self, host: str = "localhost", port: int = 8888):
        self.host = host
        self.port = port
        self.server_socket = None
        self.clients = []
        self.running = False
        self.latest_coordinates = None
        self.lock = threading.Lock()
        
    def start_server(self):
        """Start the socket server"""
        try:
            self.server_socket = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
            self.server_socket.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            self.server_socket.bind((self.host, self.port))
            self.server_socket.listen(5)
            self.running = True
            
            print(f"Socket server started on {self.host}:{self.port}")
            print("Waiting for Unity client connections...")
            
            # Start accepting connections in a separate thread
            accept_thread = threading.Thread(target=self._accept_connections, daemon=True)
            accept_thread.start()
            
        except Exception as e:
            print(f"Error starting server: {e}")
            
    def _accept_connections(self):
        """Accept client connections"""
        while self.running:
            try:
                client_socket, address = self.server_socket.accept()
                print(f"Unity client connected from {address}")
                
                # Add client to list
                with self.lock:
                    self.clients.append(client_socket)
                    
                # Start handling this client in a separate thread
                client_thread = threading.Thread(
                    target=self._handle_client, 
                    args=(client_socket, address), 
                    daemon=True
                )
                client_thread.start()
                
            except Exception as e:
                if self.running:
                    print(f"Error accepting connection: {e}")
                    
    def _handle_client(self, client_socket: socket.socket, address: Tuple[str, int]):
        """Handle individual client connection"""
        try:
            while self.running:
                # Send heartbeat to keep connection alive
                client_socket.send(b"ping\n")
                time.sleep(0.1)
                
        except Exception as e:
            print(f"Client {address} disconnected: {e}")
        finally:
            # Remove client from list
            with self.lock:
                if client_socket in self.clients:
                    self.clients.remove(client_socket)
            client_socket.close()
            
    def send_coordinates(self, x: float, y: float, z: float, confidence: float = 0.0):
        """Send coordinates to all connected Unity clients"""
        if not self.running or not self.clients:
            return
            
        # Create data packet
        data = {
            "type": "coordinates",
            "x": x,
            "y": y,
            "z": z,
            "confidence": confidence,
            "timestamp": time.time()
        }
        
        # Convert to JSON string
        message = json.dumps(data) + "\n"
        message_bytes = message.encode('utf-8')
        
        # Store latest coordinates
        with self.lock:
            self.latest_coordinates = data
            
        # Send to all connected clients
        disconnected_clients = []
        with self.lock:
            for client in self.clients:
                try:
                    client.send(message_bytes)
                except Exception as e:
                    print(f"Error sending to client: {e}")
                    disconnected_clients.append(client)
                    
        # Remove disconnected clients
        with self.lock:
            for client in disconnected_clients:
                if client in self.clients:
                    self.clients.remove(client)
                    
    def get_client_count(self) -> int:
        """Get number of connected clients"""
        with self.lock:
            return len(self.clients)
            
    def stop_server(self):
        """Stop the server and close all connections"""
        self.running = False
        
        # Close all client connections
        with self.lock:
            for client in self.clients:
                try:
                    client.close()
                except:
                    pass
            self.clients.clear()
            
        # Close server socket
        if self.server_socket:
            try:
                self.server_socket.close()
            except:
                pass
                
        print("Socket server stopped")

# Example usage
if __name__ == "__main__":
    server = CoordinateStreamServer()
    
    try:
        server.start_server()
        
        # Simulate sending coordinates (replace with your actual coordinate data)
        import random
        while True:
            # Simulate coordinate data
            x = random.uniform(-1.0, 1.0)
            y = random.uniform(-1.0, 1.0)
            z = random.uniform(0.5, 2.0)
            confidence = random.uniform(0.7, 1.0)
            
            server.send_coordinates(x, y, z, confidence)
            print(f"Sent coordinates: X={x:.3f}, Y={y:.3f}, Z={z:.3f}, Conf={confidence:.3f}")
            time.sleep(0.1)  # 10 Hz update rate
            
    except KeyboardInterrupt:
        print("\nShutting down server...")
    finally:
        server.stop_server()


