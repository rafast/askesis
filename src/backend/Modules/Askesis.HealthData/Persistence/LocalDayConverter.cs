using Askesis.SharedKernel;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Askesis.HealthData.Persistence;

internal sealed class LocalDayConverter()
    : ValueConverter<LocalDay, DateOnly>(day => day.Date, date => new LocalDay(date));
