using GVAL.CarLoc.Models;

namespace GVAL.CarLoc.Services;

public class SessionService
{
    public AppUser? CurrentUser { get; private set; }

    public bool IsAuthenticated => CurrentUser != null;

    public bool IsAdmin => CurrentUser?.Role == UserRole.Admin;

    public void SignIn(AppUser user) => CurrentUser = user;

    public void SignOut() => CurrentUser = null;
}
