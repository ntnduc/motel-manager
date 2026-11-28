using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeTour.Infrastructure.Persistence.Migrations
{
    /// <summary>Seeds the system services catalog, default code configs and VN locations for a new database.</summary>
    public partial class SeedReferenceData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(ReadSql("20261128030956_SeedReferenceData.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Wards/districts/provinces are FK-restricted; delete children first.
            migrationBuilder.Sql("DELETE FROM wards;");
            migrationBuilder.Sql("DELETE FROM districts;");
            migrationBuilder.Sql("DELETE FROM provinces;");
            migrationBuilder.Sql("DELETE FROM code_configs WHERE property_id IS NULL AND code IN ('CONTRACT', 'INVOICE');");
            migrationBuilder.Sql("DELETE FROM services WHERE owner_id IS NULL AND name_slug IN ('dien', 'nuoc', 'internet', 'rac', 'gui-xe');");
        }

        /// <summary>Reads an embedded SQL script from Persistence/Migrations/Sql.</summary>
        private static string ReadSql(string fileName)
        {
            var asm = typeof(SeedReferenceData).Assembly;
            var resource = asm.GetManifestResourceNames().Single(n => n.EndsWith("." + fileName, StringComparison.Ordinal));
            using var stream = asm.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }
}
