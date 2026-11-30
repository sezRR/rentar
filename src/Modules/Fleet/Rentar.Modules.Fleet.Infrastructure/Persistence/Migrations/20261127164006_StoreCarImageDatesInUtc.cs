using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rentar.Modules.Fleet.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Image dates become instants. The stored ones are the API host's local time, so they are read in the time zone
    /// of the process that applies the migration, the host itself when it migrates on startup, rather than in the
    /// database session's, and each keeps the moment it was uploaded at.
    /// </summary>
    public partial class StoreCarImageDatesInUtc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                ALTER TABLE fleet."CarImages"
                ALTER COLUMN "Date" TYPE timestamp with time zone USING "Date" AT TIME ZONE '{HostTimeZone()}';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                ALTER TABLE fleet."CarImages"
                ALTER COLUMN "Date" TYPE timestamp without time zone USING "Date" AT TIME ZONE '{HostTimeZone()}';
                """);
        }

        /// <summary>The IANA name PostgreSQL knows the host's local time zone by; UTC when it has none.</summary>
        private static string HostTimeZone()
        {
            var local = TimeZoneInfo.Local;
            if (local.HasIanaId)
            {
                return local.Id;
            }

            return TimeZoneInfo.TryConvertWindowsIdToIanaId(local.Id, out var ianaId) ? ianaId : "UTC";
        }
    }
}
