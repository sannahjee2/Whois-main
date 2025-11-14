using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;

namespace SimpleNetworkDB
{
    public class Database
    {
        private string connectionString =
            @"Server=localhost;Database=WhoisDB;Trusted_Connection=True;TrustServerCertificate=True;";

        //  
        public User GetUser(string loginID)
        {
            using (var conn = new SqlConnection(connectionString))
            {
                conn.Open();
                string sql = @"SELECT u.LoginID, u.UserID, u.Surname, u.Forenames, 
                                      t.TitleName, p.PositionName, l.LocationName,
                                      ph.PhoneNumber, e.EmailAddress
                               FROM Users u
                               LEFT JOIN Titles t ON u.TitleID = t.TitleID
                               LEFT JOIN Positions p ON u.PositionID = p.PositionID
                               LEFT JOIN Locations l ON u.LocationID = l.LocationID
                               LEFT JOIN Phones ph ON u.LoginID = ph.LoginID
                               LEFT JOIN Emails e ON u.LoginID = e.LoginID
                               WHERE u.LoginID = @LoginID";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@LoginID", loginID);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return new User
                            {
                                LoginID = reader["LoginID"].ToString(),
                                UserID = reader["UserID"].ToString(),
                                Surname = reader["Surname"].ToString(),
                                Forenames = reader["Forenames"].ToString(),
                                Title = reader["TitleName"]?.ToString() ?? "",
                                Position = reader["PositionName"]?.ToString() ?? "",
                                Location = reader["LocationName"]?.ToString() ?? "",
                                Phone = reader["PhoneNumber"]?.ToString() ?? "",
                                Email = reader["EmailAddress"]?.ToString() ?? ""
                            };
                        }
                    }
                }
            }
            return null;
        }

        //  Lookup specific field
        public string LookupField(string loginID, string field)
        {
            using (var conn = new SqlConnection(connectionString))
            {
                conn.Open();
                string sql = "";

                switch (field.ToLower())
                {
                    case "userid":
                        sql = "SELECT UserID FROM Users WHERE LoginID = @LoginID";
                        break;
                    case "surname":
                        sql = "SELECT Surname FROM Users WHERE LoginID = @LoginID";
                        break;
                    case "fornames":
                        sql = "SELECT Forenames FROM Users WHERE LoginID = @LoginID";
                        break;
                    case "title":
                        sql = @"SELECT t.TitleName 
                                FROM Users u 
                                JOIN Titles t ON u.TitleID = t.TitleID 
                                WHERE u.LoginID = @LoginID";
                        break;
                    case "position":
                        sql = @"SELECT p.PositionName 
                                FROM Users u 
                                JOIN Positions p ON u.PositionID = p.PositionID 
                                WHERE u.LoginID = @LoginID";
                        break;
                    case "phone":
                        sql = "SELECT PhoneNumber FROM Phones WHERE LoginID = @LoginID";
                        break;
                    case "email":
                        sql = "SELECT EmailAddress FROM Emails WHERE LoginID = @LoginID";
                        break;
                    case "location":
                        sql = @"SELECT l.LocationName 
                                FROM Users u 
                                JOIN Locations l ON u.LocationID = l.LocationID 
                                WHERE u.LoginID = @LoginID";
                        break;
                    default:
                        return null;
                }

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@LoginID", loginID);
                    var result = cmd.ExecuteScalar();
                    return result?.ToString();
                }
            }
        }

        // Update any field
        public bool UpdateField(string loginID, string field, string value)
        {
            using (var conn = new SqlConnection(connectionString))
            {
                conn.Open();

                switch (field.ToLower())
                {
                    case "userid":
                        return ExecuteUpdate(conn, "UPDATE Users SET UserID = @Value WHERE LoginID = @LoginID", loginID, value);

                    case "surname":
                        return ExecuteUpdate(conn, "UPDATE Users SET Surname = @Value WHERE LoginID = @LoginID", loginID, value);

                    case "fornames":
                        return ExecuteUpdate(conn, "UPDATE Users SET Forenames = @Value WHERE LoginID = @LoginID", loginID, value);

                    case "title":
                        // Get or create title
                        string titleID = GetOrCreateTitle(conn, value);
                        return ExecuteUpdate(conn, "UPDATE Users SET TitleID = @Value WHERE LoginID = @LoginID", loginID, titleID);

                    case "position":
                        // Get or create position
                        string positionID = GetOrCreatePosition(conn, value);
                        return ExecuteUpdate(conn, "UPDATE Users SET PositionID = @Value WHERE LoginID = @LoginID", loginID, positionID);

                    case "phone":
                        return UpdatePhone(conn, loginID, value);

                    case "email":
                        return UpdateEmail(conn, loginID, value);

                    case "location":
                        // Get or create location
                        string locationID = GetOrCreateLocation(conn, value);
                        return ExecuteUpdate(conn, "UPDATE Users SET LocationID = @Value WHERE LoginID = @LoginID", loginID, locationID);

                    default:
                        return false;
                }
            }
        }

        // 4. Add new user
        public bool AddUser(string loginID, string userID = "", string surname = "", string fornames = "")
        {
            using (var conn = new SqlConnection(connectionString))
            {
                conn.Open();

                // Check if user already exists
                string checkSql = "SELECT COUNT(*) FROM Users WHERE LoginID = @LoginID";
                using (var checkCmd = new SqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.AddWithValue("@LoginID", loginID);
                    int count = (int)checkCmd.ExecuteScalar();
                    if (count > 0) return false; // User already exists
                }

                // Insert new user 
                string insertSql = @"INSERT INTO Users (LoginID, UserID, Surname, Forenames, TitleID, PositionID, LocationID) 
                                     VALUES (@LoginID, @UserID, @Surname, @Forenames, 
                                             (SELECT TOP 1 TitleID FROM Titles), 
                                             (SELECT TOP 1 PositionID FROM Positions), 
                                             (SELECT TOP 1 LocationID FROM Locations))";

                using (var insertCmd = new SqlCommand(insertSql, conn))
                {
                    insertCmd.Parameters.AddWithValue("@LoginID", loginID);
                    insertCmd.Parameters.AddWithValue("@UserID", string.IsNullOrEmpty(userID) ? "TEMP" : userID);
                    insertCmd.Parameters.AddWithValue("@Surname", surname ?? "");
                    insertCmd.Parameters.AddWithValue("@Forenames", fornames ?? "");

                    return insertCmd.ExecuteNonQuery() > 0;
                }
            }
        }

        //  Delete user
        public bool DeleteUser(string loginID)
        {
            using (var conn = new SqlConnection(connectionString))
            {
                conn.Open();

                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        // Delete related records
                        string deleteEmails = "DELETE FROM Emails WHERE LoginID = @LoginID";
                        string deletePhones = "DELETE FROM Phones WHERE LoginID = @LoginID";
                        string deleteUser = "DELETE FROM Users WHERE LoginID = @LoginID";

                        ExecuteNonQuery(conn, transaction, deleteEmails, loginID);
                        ExecuteNonQuery(conn, transaction, deletePhones, loginID);
                        int result = ExecuteNonQuery(conn, transaction, deleteUser, loginID);

                        transaction.Commit();
                        return result > 0;
                    }
                    catch
                    {
                        transaction.Rollback();
                        return false;
                    }
                }
            }
        }

        //  HELPER METHODS 

        private bool ExecuteUpdate(SqlConnection conn, string sql, string loginID, string value)
        {
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@LoginID", loginID);
                cmd.Parameters.AddWithValue("@Value", value);
                return cmd.ExecuteNonQuery() > 0;
            }
        }

        private int ExecuteNonQuery(SqlConnection conn, SqlTransaction transaction, string sql, string loginID)
        {
            using (var cmd = new SqlCommand(sql, conn, transaction))
            {
                cmd.Parameters.AddWithValue("@LoginID", loginID);
                return cmd.ExecuteNonQuery();
            }
        }

        private string GetOrCreateTitle(SqlConnection conn, string titleName)
        {
            string sql = "SELECT TitleID FROM Titles WHERE TitleName = @TitleName";
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@TitleName", titleName);
                var result = cmd.ExecuteScalar();
                if (result != null) return result.ToString();
            }

            // Create new title
            string newTitleID = "T" + (GetMaxID(conn, "Titles", "TitleID", "T") + 1).ToString("D3");
            string insertSql = "INSERT INTO Titles (TitleID, TitleName) VALUES (@TitleID, @TitleName)";
            using (var cmd = new SqlCommand(insertSql, conn))
            {
                cmd.Parameters.AddWithValue("@TitleID", newTitleID);
                cmd.Parameters.AddWithValue("@TitleName", titleName);
                cmd.ExecuteNonQuery();
            }
            return newTitleID;
        }

        private string GetOrCreatePosition(SqlConnection conn, string positionName)
        {
            string sql = "SELECT PositionID FROM Positions WHERE PositionName = @PositionName";
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@PositionName", positionName);
                var result = cmd.ExecuteScalar();
                if (result != null) return result.ToString();
            }

            // Create new position
            string newPositionID = "P" + (GetMaxID(conn, "Positions", "PositionID", "P") + 1).ToString("D3");
            string insertSql = "INSERT INTO Positions (PositionID, PositionName) VALUES (@PositionID, @PositionName)";
            using (var cmd = new SqlCommand(insertSql, conn))
            {
                cmd.Parameters.AddWithValue("@PositionID", newPositionID);
                cmd.Parameters.AddWithValue("@PositionName", positionName);
                cmd.ExecuteNonQuery();
            }
            return newPositionID;
        }

        private string GetOrCreateLocation(SqlConnection conn, string locationName)
        {
            string sql = "SELECT LocationID FROM Locations WHERE LocationName = @LocationName";
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@LocationName", locationName);
                var result = cmd.ExecuteScalar();
                if (result != null) return result.ToString();
            }

            // Create new location
            string newLocationID = "LOC" + (GetMaxID(conn, "Locations", "LocationID", "LOC") + 1).ToString("D3");
            string insertSql = "INSERT INTO Locations (LocationID, LocationName) VALUES (@LocationID, @LocationName)";
            using (var cmd = new SqlCommand(insertSql, conn))
            {
                cmd.Parameters.AddWithValue("@LocationID", newLocationID);
                cmd.Parameters.AddWithValue("@LocationName", locationName);
                cmd.ExecuteNonQuery();
            }
            return newLocationID;
        }

        private bool UpdatePhone(SqlConnection conn, string loginID, string phoneNumber)
        {
            // Check if phone exists
            string checkSql = "SELECT COUNT(*) FROM Phones WHERE LoginID = @LoginID";
            using (var checkCmd = new SqlCommand(checkSql, conn))
            {
                checkCmd.Parameters.AddWithValue("@LoginID", loginID);
                int count = (int)checkCmd.ExecuteScalar();

                string sql = count > 0 ?
                    "UPDATE Phones SET PhoneNumber = @PhoneNumber WHERE LoginID = @LoginID" :
                    "INSERT INTO Phones (LoginID, PhoneNumber) VALUES (@LoginID, @PhoneNumber)";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@LoginID", loginID);
                    cmd.Parameters.AddWithValue("@PhoneNumber", phoneNumber);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        private bool UpdateEmail(SqlConnection conn, string loginID, string emailAddress)
        {
            // Check if email exists
            string checkSql = "SELECT COUNT(*) FROM Emails WHERE LoginID = @LoginID";
            using (var checkCmd = new SqlCommand(checkSql, conn))
            {
                checkCmd.Parameters.AddWithValue("@LoginID", loginID);
                int count = (int)checkCmd.ExecuteScalar();

                string sql = count > 0 ?
                    "UPDATE Emails SET EmailAddress = @EmailAddress WHERE LoginID = @LoginID" :
                    "INSERT INTO Emails (LoginID, EmailAddress) VALUES (@LoginID, @EmailAddress)";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@LoginID", loginID);
                    cmd.Parameters.AddWithValue("@EmailAddress", emailAddress);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }
        //Updates the maximum ID retrieval
        private int GetMaxID(SqlConnection conn, string tableName, string idColumn, string prefix)
        {
            string sql = $"SELECT MAX(CAST(SUBSTRING({idColumn}, {prefix.Length + 1}, LEN({idColumn})) AS INT)) FROM {tableName} WHERE {idColumn} LIKE '{prefix}%'";
            using (var cmd = new SqlCommand(sql, conn))
            {
                var result = cmd.ExecuteScalar();
                return result == DBNull.Value ? 0 : (int)result;
            }
        }
    }
}