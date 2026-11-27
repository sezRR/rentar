using Microsoft.EntityFrameworkCore;
using System;

namespace Rentar.Shared.Infrastructure.Persistence;

public static class ModelConfigurationBuilderExtensions
{
    extension(ModelConfigurationBuilder configurationBuilder)
    {
        /// <summary>
        /// Npgsql maps DateTime to "timestamp with time zone", which rejects values whose Kind is not Utc. A DateTime
        /// holds a local wall-clock date, such as a rental's period, so it is stored without a time zone. Instants,
        /// such as when an image was uploaded, are DateTimeOffset values in UTC and keep "timestamp with time zone".
        /// </summary>
        public ModelConfigurationBuilder UseTimestampWithoutTimeZone()
        {
            configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp without time zone");
            return configurationBuilder;
        }
    }
}
