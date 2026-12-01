using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MVCAssignment.Migrations
{
    /// <inheritdoc />
    public partial class CreateDB : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FoodItemPhotos_Categories_CategoryId",
                table: "FoodItemPhotos");

            migrationBuilder.DropForeignKey(
                name: "FK_FoodItemPhotos_FoodItemPhotos_FoodItemPhotoPhotoId",
                table: "FoodItemPhotos");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderFoodItems_FoodItemPhotos_FoodItemPhotoPhotoId",
                table: "OrderFoodItems");

            migrationBuilder.DropIndex(
                name: "IX_OrderFoodItems_FoodItemPhotoPhotoId",
                table: "OrderFoodItems");

            migrationBuilder.DropIndex(
                name: "IX_FoodItemPhotos_CategoryId",
                table: "FoodItemPhotos");

            migrationBuilder.DropIndex(
                name: "IX_FoodItemPhotos_FoodItemPhotoPhotoId",
                table: "FoodItemPhotos");

            migrationBuilder.DropColumn(
                name: "FoodItemPhotoPhotoId",
                table: "OrderFoodItems");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "FoodItemPhotos");

            migrationBuilder.DropColumn(
                name: "FoodItemPhotoPhotoId",
                table: "FoodItemPhotos");

            migrationBuilder.AlterColumn<string>(
                name: "ImagePath",
                table: "FoodItemPhotos",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "FoodItemId",
                table: "FoodItemPhotos",
                type: "nvarchar(4)",
                maxLength: 4,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(4)",
                oldMaxLength: 4,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FoodItemPhotoPhotoId",
                table: "OrderFoodItems",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ImagePath",
                table: "FoodItemPhotos",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            migrationBuilder.AlterColumn<string>(
                name: "FoodItemId",
                table: "FoodItemPhotos",
                type: "nvarchar(4)",
                maxLength: 4,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(4)",
                oldMaxLength: 4);

            migrationBuilder.AddColumn<string>(
                name: "CategoryId",
                table: "FoodItemPhotos",
                type: "nvarchar(4)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "FoodItemPhotoPhotoId",
                table: "FoodItemPhotos",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderFoodItems_FoodItemPhotoPhotoId",
                table: "OrderFoodItems",
                column: "FoodItemPhotoPhotoId");

            migrationBuilder.CreateIndex(
                name: "IX_FoodItemPhotos_CategoryId",
                table: "FoodItemPhotos",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_FoodItemPhotos_FoodItemPhotoPhotoId",
                table: "FoodItemPhotos",
                column: "FoodItemPhotoPhotoId");

            migrationBuilder.AddForeignKey(
                name: "FK_FoodItemPhotos_Categories_CategoryId",
                table: "FoodItemPhotos",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_FoodItemPhotos_FoodItemPhotos_FoodItemPhotoPhotoId",
                table: "FoodItemPhotos",
                column: "FoodItemPhotoPhotoId",
                principalTable: "FoodItemPhotos",
                principalColumn: "PhotoId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderFoodItems_FoodItemPhotos_FoodItemPhotoPhotoId",
                table: "OrderFoodItems",
                column: "FoodItemPhotoPhotoId",
                principalTable: "FoodItemPhotos",
                principalColumn: "PhotoId");
        }
    }
}
