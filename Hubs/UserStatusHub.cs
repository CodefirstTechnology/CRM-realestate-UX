using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;

namespace RealEstateCRM.Hubs
{
    public class UserStatusHub : Hub
    {
        public const string HubPath = "/hubs/user-status";
        public const string AdminsGroupName = "AdminsGroup";

        private readonly RealEstateDbContext _context;

        public UserStatusHub(RealEstateDbContext context)
        {
            _context = context;
        }

        public override async Task OnConnectedAsync()
        {
            await base.OnConnectedAsync();
            var httpContext = Context.GetHttpContext();
            var userIdStr = httpContext?.Request.Query["userId"].ToString()
                ?? Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? Context.User?.FindFirst("sub")?.Value;

            if (int.TryParse(userIdStr, out var userId) && userId > 0)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}");

                var user = await _context.Users.AsNoTracking()
                    .Include(u => u.Role)
                    .FirstOrDefaultAsync(u => u.Id == userId);

                if (user?.Role != null)
                {
                    var roleName = (user.Role.Name ?? "").Trim().ToLowerInvariant();
                    if (roleName.Contains("admin") || roleName.Contains("manager"))
                    {
                        await Groups.AddToGroupAsync(Context.ConnectionId, AdminsGroupName);
                    }
                }
            }
        }
    }
}
