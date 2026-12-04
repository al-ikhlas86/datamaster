using DataMaster.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataMaster.Data.Migrations
{
    /// <summary>
    /// Struktur Organisasi Edisi Perusahaan (2026-12-04): bagian, jabatan, penugasan (masa bakti + SK). Hanya menambah tabel baru.
    /// Ditulis tangan (snapshot disunting selaras); kecocokannya dijaga tes HasPendingModelChanges.
    /// </summary>
    [DbContext(typeof(DataMasterDbContext))]
    [Migration("20261204100000_AddStrukturOrganisasi")]
    public partial class AddStrukturOrganisasi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BagianOrganisasi",
                columns: table => new
                {
                    BagianOrganisasiId = table.Column<int>(type: "INTEGER", nullable: false).Annotation("Sqlite:Autoincrement", true),
                    Nama = table.Column<string>(type: "TEXT", nullable: false),
                },
                constraints: table => table.PrimaryKey("PK_BagianOrganisasi", x => x.BagianOrganisasiId));

            migrationBuilder.CreateTable(
                name: "JabatanOrganisasi",
                columns: table => new
                {
                    JabatanOrganisasiId = table.Column<int>(type: "INTEGER", nullable: false).Annotation("Sqlite:Autoincrement", true),
                    BagianOrganisasiId = table.Column<int>(type: "INTEGER", nullable: true),
                    Nama = table.Column<string>(type: "TEXT", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JabatanOrganisasi", x => x.JabatanOrganisasiId);
                    table.ForeignKey("FK_JabatanOrganisasi_BagianOrganisasi_BagianOrganisasiId", x => x.BagianOrganisasiId,
                        "BagianOrganisasi", "BagianOrganisasiId", onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PenugasanJabatan",
                columns: table => new
                {
                    PenugasanJabatanId = table.Column<int>(type: "INTEGER", nullable: false).Annotation("Sqlite:Autoincrement", true),
                    JabatanOrganisasiId = table.Column<int>(type: "INTEGER", nullable: false),
                    GuruId = table.Column<int>(type: "INTEGER", nullable: false),
                    Mulai = table.Column<System.DateOnly>(type: "TEXT", nullable: false),
                    Selesai = table.Column<System.DateOnly>(type: "TEXT", nullable: true),
                    NomorSk = table.Column<string>(type: "TEXT", nullable: true),
                    BerkasSk = table.Column<string>(type: "TEXT", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PenugasanJabatan", x => x.PenugasanJabatanId);
                    table.ForeignKey("FK_PenugasanJabatan_Guru_GuruId", x => x.GuruId, "Guru", "GuruId", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey("FK_PenugasanJabatan_JabatanOrganisasi_JabatanOrganisasiId", x => x.JabatanOrganisasiId,
                        "JabatanOrganisasi", "JabatanOrganisasiId", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex("IX_BagianOrganisasi_Nama", "BagianOrganisasi", "Nama", unique: true);
            migrationBuilder.CreateIndex("IX_JabatanOrganisasi_BagianOrganisasiId", "JabatanOrganisasi", "BagianOrganisasiId");
            migrationBuilder.CreateIndex("IX_PenugasanJabatan_GuruId", "PenugasanJabatan", "GuruId");
            migrationBuilder.CreateIndex("IX_PenugasanJabatan_JabatanOrganisasiId", "PenugasanJabatan", "JabatanOrganisasiId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable("PenugasanJabatan");
            migrationBuilder.DropTable("JabatanOrganisasi");
            migrationBuilder.DropTable("BagianOrganisasi");
        }
    }
}
