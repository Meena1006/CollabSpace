using CollabSpace.Entity;

namespace CollabSpace.Dao
{
    public interface IUserDao
    {
        int AddUser(User user);
        User? GetUserById(int userId);
        User? GetUserByEmail(string email);
        List<User> GetAllUsers();
        bool UpdateUser(User user);
        bool DeleteUser(int userId);
    }
}
