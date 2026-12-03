using Daycord.Core.Domain.Entities;

namespace Daycord.Core.Application.Models;

public sealed record TaskCreation(TaskItem Task, PlanningPeriod? PlanningPeriod);
