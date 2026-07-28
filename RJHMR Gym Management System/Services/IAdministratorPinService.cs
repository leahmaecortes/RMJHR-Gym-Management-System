namespace RJHMR_Gym_Management_System.Services;

public sealed record AdministratorPinResult(bool Success, string Message, string AuthorisedBy = "");

public interface IAdministratorPinService
{
    AdministratorPinResult VerifyAdministratorPin(string pin);
    AdministratorPinResult SetAdministratorPin(string administratorUserName, string pin);
}
