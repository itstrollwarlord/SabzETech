using System.Threading.Tasks;
using SabzETech.Models;

namespace SabzETech.Services
{
    public interface IRiskEvaluationService
    {
        Task EvaluateAndRecordRisksAsync(SensorReading reading);
        Task EvaluateReadingAsync(SensorReading reading, MonitoringStation monitoringStation);
    }
}