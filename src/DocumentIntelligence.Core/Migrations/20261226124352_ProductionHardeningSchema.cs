using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentIntelligence.Core.Migrations
{
    /// <inheritdoc />
    public partial class ProductionHardeningSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DocumentEmbeddings_DocumentId_PageNumber_ChunkIndex",
                table: "DocumentEmbeddings");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:vector", ",,");

            migrationBuilder.AddColumn<int>(
                name: "AttemptCount",
                table: "Documents",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "Documents",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ProcessingStartedAt",
                table: "Documents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Documents_OwnerId",
                table: "Documents",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_Status_UploadedAt",
                table: "Documents",
                columns: new[] { "Status", "UploadedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentEmbeddings_DocumentId_EmbeddingModel_PageNumber_Chu~",
                table: "DocumentEmbeddings",
                columns: new[] { "DocumentId", "EmbeddingModel", "PageNumber", "ChunkIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentEmbeddings_Embedding",
                table: "DocumentEmbeddings",
                column: "Embedding")
                .Annotation("Npgsql:IndexMethod", "hnsw")
                .Annotation("Npgsql:IndexOperators", new[] { "vector_cosine_ops" });

            migrationBuilder.AddForeignKey(
                name: "FK_DocumentEmbeddings_Documents_DocumentId",
                table: "DocumentEmbeddings",
                column: "DocumentId",
                principalTable: "Documents",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DocumentEmbeddings_Documents_DocumentId",
                table: "DocumentEmbeddings");

            migrationBuilder.DropIndex(
                name: "IX_Documents_OwnerId",
                table: "Documents");

            migrationBuilder.DropIndex(
                name: "IX_Documents_Status_UploadedAt",
                table: "Documents");

            migrationBuilder.DropIndex(
                name: "IX_DocumentEmbeddings_DocumentId_EmbeddingModel_PageNumber_Chu~",
                table: "DocumentEmbeddings");

            migrationBuilder.DropIndex(
                name: "IX_DocumentEmbeddings_Embedding",
                table: "DocumentEmbeddings");

            migrationBuilder.DropColumn(
                name: "AttemptCount",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "ProcessingStartedAt",
                table: "Documents");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentEmbeddings_DocumentId_PageNumber_ChunkIndex",
                table: "DocumentEmbeddings",
                columns: new[] { "DocumentId", "PageNumber", "ChunkIndex" },
                unique: true);
        }
    }
}
