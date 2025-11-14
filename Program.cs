using System;
using System.Net;
using System.Net.Sockets;
using System.IO;
using Microsoft.Data.SqlClient;

namespace SimpleNetworkDB
{
    class Program
    {
        
        static Database db = new Database();  //SQL Database
        static bool debug = false; 

        static void Main(string[] args)
        {
            if (args.Length == 0)
            {
                 
                Console.WriteLine("Starting Server");
                RunServer();
            }
            else
            {
                
                for (int i = 0; i < args.Length; i++)
                {
                    ProcessCommand(args[i]);
                }
            }
        }

         
        // STATIC CLIENT - Command line processing
        
        static void ProcessCommand(string command)
        {
            if (debug) Console.WriteLine($"\nCommand: {command}");

            try
            {
                string[] slice = command.Split(new char[] { '?' }, 2);
                string ID = slice[0];
                string operation = null;
                string update = null;
                string field = null;

                if (slice.Length == 2)
                {
                    operation = slice[1];

                    // Check for delete command 
                    if (operation == "")
                    {
                        Delete(ID);
                        return;
                    }

                    string[] pieces = operation.Split(new char[] { '=' }, 2);
                    field = pieces[0];
                    if (pieces.Length == 2) update = pieces[1];
                }

                if (debug) Console.Write($"Operation on ID '{ID}'");

                // user exists for lookup/dump operations
                if (operation == null || update == null)
                {
                    if (!UserExists(ID))
                    {
                        Console.WriteLine($"User '{ID}' not known");
                        return;
                    }
                }

                if (operation == null)
                {
                    Dump(ID);
                }
                else if (update == null)
                {
                    Lookup(ID, field);
                }
                else
                {
                    Update(ID, field, update);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"Fault in Command Processing: {e.Message}");
            }
        }

        static void Dump(string ID)
        {
            User user = db.GetUser(ID);
            if (user != null)
            {
                Console.WriteLine($"UserID={user.UserID}");
                Console.WriteLine($"Surname={user.Surname}");
                Console.WriteLine($"Fornames={user.Forenames}");
                Console.WriteLine($"Title={user.Title}");
                Console.WriteLine($"Position={user.Position}");
                Console.WriteLine($"Phone={user.Phone}");
                Console.WriteLine($"Email={user.Email}");
                Console.WriteLine($"location={user.Location}");
            }
            else
            {
                Console.WriteLine($"User '{ID}' not found");
            }
        }

        static void Lookup(string ID, string field)
        {
            if (debug) Console.WriteLine($" lookup field '{field}'");

            string result = db.LookupField(ID, field);
            if (result != null)
            {
                Console.WriteLine(result);
            }
            else
            {
                Console.WriteLine($"Field '{field}' not found for user '{ID}'");
            }
        }

        static void Update(string ID, string field, string update)
        {
            if (debug) Console.WriteLine($" update field '{field}' to '{update}'");

            // Ensure user exists
            if (!UserExists(ID))
            {
                // Create new user if doesn't exist
                db.AddUser(ID);
            }

            bool success = db.UpdateField(ID, field, update);
            Console.WriteLine(success ? "OK" : "Update failed");
        }

        static void Delete(string ID)
        {
            if (debug) Console.WriteLine($"Delete record '{ID}' from DataBase");

            bool success = db.DeleteUser(ID);
            Console.WriteLine(success ? "OK" : "User not found");
        }

        static bool UserExists(string loginID)
        {
            return db.GetUser(loginID) != null;
        }

         
        // NETWORK SERVER
        
        static void RunServer()
        {
            TcpListener listener;
            Socket connection;
            NetworkStream socketStream;

            try
            {
                listener = new TcpListener(IPAddress.Any, 443);
                listener.Start();

                while (true)
                {
                    if (debug) Console.WriteLine("Server Waiting connection...");
                    connection = listener.AcceptSocket();

                    // Add timeouts as required by assignment
                    connection.SendTimeout = 1000;
                    connection.ReceiveTimeout = 1000;

                    socketStream = new NetworkStream(connection);
                    DoRequest(socketStream);
                    socketStream.Close();
                    connection.Close();
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
            }

            if (debug) Console.WriteLine("Terminating Server");
        }

        static void DoRequest(NetworkStream socketStream)
        {
            StreamWriter sw = new StreamWriter(socketStream);
            StreamReader sr = new StreamReader(socketStream);

            try
            {
                if (debug) Console.WriteLine("Waiting for input from client...");
                string line = sr.ReadLine();

                 
                if (line == null)
                {
                    if (debug) Console.WriteLine("Ignore null command");
                    return;
                }

                Console.WriteLine($"Received Network Command: '{line}'");

                // POST request - UPDATE
                if (line == "POST / HTTP/1.1")
                {
                    if (debug) Console.WriteLine("Received an update request");

                    int content_length = 0;

                     
                    while (true)
                    {
                        line = sr.ReadLine();
                        if (line == null)
                        {
                            if (debug) Console.WriteLine("Client disconnected");
                            return;
                        }
                        if (line == "") break; // End of headers

                        if (debug) Console.WriteLine($"Skipped Header Line: '{line}'");

                        if (line.StartsWith("Content-Length: "))
                        {
                            content_length = int.Parse(line.Substring(16));
                        }
                    }

                    // Read POST data
                    if (content_length > 0)
                    {
                        string postData = "";
                        for (int i = 0; i < content_length; i++)
                        {
                            int charRead = sr.Read();
                            if (charRead == -1) break;
                            postData += (char)charRead;
                        }

                        if (debug) Console.WriteLine($"Raw POST Data: '{postData}'");

                         
                        if (postData.Contains("&"))
                        {
                            string[] slices = postData.Split(new char[] { '&' }, 2);

                            // Validate field names
                            if (slices.Length < 2 || !slices[0].StartsWith("name=") || !slices[1].StartsWith("location="))
                            {
                                sw.WriteLine("HTTP/1.1 400 Bad Request");
                                sw.WriteLine("Content-Type: text/plain");
                                sw.WriteLine();
                                sw.Flush();
                                Console.WriteLine($"Unrecognised command: '{postData}'");
                                return;
                            }

                            string ID = slices[0].Substring(5);
                            string value = slices[1].Substring(9);

                            if (debug) Console.WriteLine($"Received an update request for '{ID}' to '{value}'");

                          
                            if (!UserExists(ID))
                            {
                                
                                db.AddUser(ID);
                            }

                            // Update database
                            bool success = db.UpdateField(ID, "location", value);

                            
                            sw.WriteLine("HTTP/1.1 200 OK");
                            sw.WriteLine("Content-Type: text/plain");
                            sw.WriteLine();
                            sw.Flush();
                            return;
                        }
                    }

                    // Invalid request
                    sw.WriteLine("HTTP/1.1 400 Bad Request");
                    sw.WriteLine("Content-Type: text/plain");
                    sw.WriteLine();
                    sw.Flush();
                }
                // GET request - LOOKUP
                else if (line.StartsWith("GET /?name=") && line.EndsWith(" HTTP/1.1"))
                {
                    if (debug) Console.WriteLine("Received a lookup request");

                    // Extract ID from: GET /?name=user1 HTTP/1.1
                    string[] slices = line.Split(' ');
                    string ID = slices[1].Substring(7);  

                    Console.WriteLine($"Looking up user: '{ID}'");

                    string result = db.LookupField(ID, "location");
                    if (result != null)
                    {
                        sw.WriteLine("HTTP/1.1 200 OK");
                        sw.WriteLine("Content-Type: text/plain");
                        sw.WriteLine();
                        sw.WriteLine(result);
                        Console.WriteLine($"Performed Lookup on '{ID}' returning '{result}'");
                    }
                    else
                    {
                        sw.WriteLine("HTTP/1.1 404 Not Found");
                        sw.WriteLine("Content-Type: text/plain");
                        sw.WriteLine();
                        Console.WriteLine($"Performed Lookup on '{ID}' returning '404 Not Found'");
                    }
                    sw.Flush();
                }
                else
                {
                    // Unrecognized command
                    Console.WriteLine($"Unrecognised command: '{line}'");
                    sw.WriteLine("HTTP/1.1 400 Bad Request");
                    sw.WriteLine("Content-Type: text/plain");
                    sw.WriteLine();
                    sw.Flush();
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"Fault in Network Request: {e.Message}");
            }
            finally
            {
                sw.Close();
                sr.Close();
            }
        }
    }
}