using Microsoft.AspNetCore.SignalR;
using System.Threading.Tasks;
using CamMonitor.Core.Models;
using CamMonitor.Core.Analytics;

namespace CamMonitor.Web.Hubs
{
    public class CameraHub : Hub
    {
        public async Task JoinCameraGroup(int cameraId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Camera_{cameraId}");
        }

        public async Task LeaveCameraGroup(int cameraId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Camera_{cameraId}");
        }

        public async Task SendPtzCommand(int cameraId, string command, double value)
        {
            await Clients.OthersInGroup($"Camera_{cameraId}").SendAsync("ReceivePtzAction", cameraId, command, value);
        }
    }
}
