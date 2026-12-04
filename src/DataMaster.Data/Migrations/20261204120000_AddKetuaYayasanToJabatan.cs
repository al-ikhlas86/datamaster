using DataMaster.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataMaster.Data.Migrations
{
    /// <summary>
    /// Penanda jabatan bawaan "Ketua Yayasan" (2026-12-04). Ditulis tangan (snapshot disunting selaras); kecocokannya dijaga tes HasPendingModelChanges.
    /// </summary>
    [DbContext(typeof(DataMasterDbContext))]
    [Migration("20261204120000_AddKetuaYayasanToJabatan")]
    public partial class AddKetuaYayasanToJabatan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.AddColumn<bool>(name: "KetuaYayasan", table: "JabatanOrganisasi", type: "INTEGER", nullable: false, defaultValue: false);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropColumn(name: "KetuaYayasan", table: "JabatanOrganisasi");
    }
}
