namespace RMJHR_Gym_Management_System.Services;

public interface IAppDateTimeProvider
{
    DateTime Now { get; }
    DateTime Today { get; }
}
