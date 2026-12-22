namespace EverDriveUpdater.Models;

/// <summary>An error the user can act on. It is printed without a stack trace.</summary>
public class UserException : Exception
{
    public UserException(string message) : base(message) { }
}
