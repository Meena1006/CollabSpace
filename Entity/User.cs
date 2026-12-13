using System.Text.RegularExpressions;

namespace CollabSpace.Entity
{
    /// <summary>
    /// Represents a registered user in CollabSpace.
    /// </summary>
    public class User
    {
        private int _userId;
        private string _firstName = string.Empty;
        private string _lastName = string.Empty;
        private string _email = string.Empty;

        private static readonly Regex EmailRegex = new(
            @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public int UserID
        {
            get => _userId;
            set
            {
                if (value < 0)
                    throw new ArgumentException("UserID cannot be negative.", nameof(value));
                _userId = value;
            }
        }

        public string FirstName
        {
            get => _firstName;
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("FirstName cannot be empty or whitespace.", nameof(value));
                _firstName = value.Trim();
            }
        }

        public string LastName
        {
            get => _lastName;
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("LastName cannot be empty or whitespace.", nameof(value));
                _lastName = value.Trim();
            }
        }

        public string Email
        {
            get => _email;
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("Email cannot be empty.", nameof(value));
                var trimmed = value.Trim();
                if (!EmailRegex.IsMatch(trimmed))
                    throw new ArgumentException($"Invalid email format: '{trimmed}'", nameof(value));
                _email = trimmed;
            }
        }

        public string FullName => $"{FirstName} {LastName}".Trim();

        public User()
        {
        }

        public User(int userId, string firstName, string lastName, string email)
        {
            UserID = userId;
            FirstName = firstName;
            LastName = lastName;
            Email = email;
        }

        public User(string firstName, string lastName, string email)
            : this(0, firstName, lastName, email)
        {
        }

        public override string ToString()
        {
            return $"User [ID={UserID}, Name={FullName}, Email={Email}]";
        }
    }
}
