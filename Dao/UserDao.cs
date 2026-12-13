using System.Collections.Concurrent;
using System.Data;
using Microsoft.Data.SqlClient;
using CollabSpace.Entity;
using CollabSpace.Util;

namespace CollabSpace.Dao
{
    public class UserDao : IUserDao
    {
        private static readonly ConcurrentDictionary<int, User> _inMemoryStore = new();
        private static int _nextId = 13;

        static UserDao()
        {
            var seedUsers = new[]
            {
                new User(1, "Arun", "Kumar", "arun.kumar@collabspace.io"),
                new User(2, "Priya", "Sharma", "priya.sharma@collabspace.io"),
                new User(3, "Karthik", "Raja", "karthik.raja@collabspace.io"),
                new User(4, "Deepa", "Venkat", "deepa.venkat@collabspace.io"),
                new User(5, "Suresh", "Raman", "suresh.raman@collabspace.io"),
                new User(6, "Ananya", "Iyer", "ananya.iyer@collabspace.io"),
                new User(7, "Vikram", "Malhotra", "vikram.malhotra@collabspace.io"),
                new User(8, "Neha", "Patel", "neha.patel@collabspace.io"),
                new User(9, "Rajesh", "Nair", "rajesh.nair@collabspace.io"),
                new User(10, "Pooja", "Hegde", "pooja.hegde@collabspace.io"),
                new User(11, "Manoj", "Tiwari", "manoj.tiwari@collabspace.io"),
                new User(12, "Sneha", "Reddy", "sneha.reddy@collabspace.io")
            };
            foreach (var u in seedUsers) _inMemoryStore[u.UserID] = u;
        }

        public int AddUser(User user)
        {
            ArgumentNullException.ThrowIfNull(user);

            if (!DBConnection.IsDatabaseOnline())
            {
                var id = Interlocked.Increment(ref _nextId);
                user.UserID = id;
                _inMemoryStore[id] = user;
                return id;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                INSERT INTO dbo.Users (FirstName, LastName, Email)
                VALUES (@FirstName, @LastName, @Email);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@FirstName", SqlDbType.NVarChar, 50).Value = user.FirstName;
            cmd.Parameters.Add("@LastName", SqlDbType.NVarChar, 50).Value = user.LastName;
            cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 100).Value = user.Email;

            var newId = (int)cmd.ExecuteScalar();
            user.UserID = newId;
            return newId;
        }

        public User? GetUserById(int userId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                _inMemoryStore.TryGetValue(userId, out var user);
                return user;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "SELECT UserID, FirstName, LastName, Email FROM dbo.Users WHERE UserID = @UserID;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new User(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3));
            }
            return null;
        }

        public User? GetUserByEmail(string email)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.Values.FirstOrDefault(u => u.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "SELECT UserID, FirstName, LastName, Email FROM dbo.Users WHERE Email = @Email;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 100).Value = email;

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new User(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3));
            }
            return null;
        }

        public List<User> GetAllUsers()
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.Values.OrderBy(u => u.UserID).ToList();
            }

            var users = new List<User>();
            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "SELECT UserID, FirstName, LastName, Email FROM dbo.Users ORDER BY UserID ASC;";
            using var cmd = new SqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                users.Add(new User(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3)));
            }
            return users;
        }

        public bool UpdateUser(User user)
        {
            ArgumentNullException.ThrowIfNull(user);

            if (!DBConnection.IsDatabaseOnline())
            {
                _inMemoryStore[user.UserID] = user;
                return true;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                UPDATE dbo.Users
                SET FirstName = @FirstName, LastName = @LastName, Email = @Email
                WHERE UserID = @UserID;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@UserID", SqlDbType.Int).Value = user.UserID;
            cmd.Parameters.Add("@FirstName", SqlDbType.NVarChar, 50).Value = user.FirstName;
            cmd.Parameters.Add("@LastName", SqlDbType.NVarChar, 50).Value = user.LastName;
            cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 100).Value = user.Email;

            return cmd.ExecuteNonQuery() > 0;
        }

        public bool DeleteUser(int userId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.TryRemove(userId, out _);
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "DELETE FROM dbo.Users WHERE UserID = @UserID;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;

            return cmd.ExecuteNonQuery() > 0;
        }
    }
}
