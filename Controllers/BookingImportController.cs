using System.Globalization;
using System.Security.Claims;
using System.Xml;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using _890.Data;
using _890.Models;
using _890.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace _890.Controllers;

[Authorize(Roles = "Admin")]
public class BookingImportController(
    ApplicationDbContext dbContext,
    IMemoryCache memoryCache) : Controller
{
    private const int MaxFileSize = 5 * 1024 * 1024;
    private const int MaxDataRows = 1000;
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(20);
    private static readonly string[] ExpectedHeaders =
    [
        "Mã đặt phòng",
        "Tên khách hàng",
        "Ngày nhận phòng",
        "Ngày trả phòng",
        "Tổng tiền",
        "Mã hạng phòng"
    ];

    [HttpGet]
    public IActionResult Index()
    {
        return View(new BookingImportViewModel
        {
            SuccessMessage = TempData["ImportMessage"] as string
        });
    }

    [HttpGet]
    public IActionResult Template()
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Đặt phòng");
        for (var index = 0; index < ExpectedHeaders.Length; index++)
        {
            worksheet.Cell(1, index + 1).Value = ExpectedHeaders[index];
        }

        var header = worksheet.Range(1, 1, 1, ExpectedHeaders.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#0d6efd");
        header.Style.Alignment.WrapText = true;
        worksheet.Columns(1, ExpectedHeaders.Length).AdjustToContents();
        worksheet.Column(1).Width = 22;
        worksheet.Column(2).Width = 28;
        worksheet.Column(3).Width = 18;
        worksheet.Column(4).Width = 18;
        worksheet.Column(5).Width = 18;
        worksheet.Column(6).Width = 20;
        worksheet.SheetView.FreezeRows(1);
        worksheet.RangeUsed()?.SetAutoFilter();

        var instructions = workbook.Worksheets.Add("Hướng dẫn");
        instructions.Cell(1, 1).Value = "Hướng dẫn nhập đặt phòng";
        instructions.Cell(1, 1).Style.Font.Bold = true;
        instructions.Cell(2, 1).Value = "Chỉ nhập dữ liệu trong trang tính Đặt phòng; không đổi tên hoặc thứ tự các cột.";
        instructions.Cell(3, 1).Value = "Ngày nhập kiểu ngày Excel hoặc văn bản yyyy-MM-dd / dd/MM/yyyy.";
        instructions.Cell(4, 1).Value = "Tổng tiền phải là số lớn hơn 0. Mã hạng phòng phải tồn tại trong hệ thống.";
        instructions.Cell(5, 1).Value = "Mã đặt phòng tối đa 20 ký tự; tên khách hàng tối đa 150 ký tự.";
        instructions.Cell(6, 1).Value = "Khi mã đã tồn tại, bước xác nhận cho phép ghi đè hoặc bỏ qua dòng đó.";
        instructions.Column(1).Width = 105;
        instructions.SheetView.FreezeRows(1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(
            stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "mau-nhap-dat-phong.xlsx");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxFileSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxFileSize)]
    public async Task<IActionResult> Preview(IFormFile? file)
    {
        var model = new BookingImportViewModel();
        if (file is null || file.Length == 0)
        {
            model.ErrorMessage = "Vui lòng chọn file Excel có dữ liệu.";
            return View("Index", model);
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            model.ErrorMessage = "Chỉ chấp nhận file Excel định dạng .xlsx.";
            return View("Index", model);
        }

        if (file.Length > MaxFileSize)
        {
            model.ErrorMessage = "Dung lượng file không được vượt quá 5 MB.";
            return View("Index", model);
        }

        List<BookingImportRowViewModel> rows;
        try
        {
            await using var stream = file.OpenReadStream();
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();
            if (worksheet is null)
            {
                model.ErrorMessage = "File Excel không có trang tính để nhập.";
                return View("Index", model);
            }

            var headers = Enumerable.Range(1, ExpectedHeaders.Length)
                .Select(column => worksheet.Cell(1, column).GetString().Trim())
                .ToArray();
            if (!headers.SequenceEqual(ExpectedHeaders, StringComparer.OrdinalIgnoreCase))
            {
                model.ErrorMessage = "Tên hoặc thứ tự cột trong file không đúng. Hãy tải và dùng file mẫu.";
                return View("Index", model);
            }

            if ((worksheet.LastColumnUsed()?.ColumnNumber() ?? ExpectedHeaders.Length) >
                ExpectedHeaders.Length)
            {
                model.ErrorMessage = "File có thêm cột ngoài mẫu; hãy xóa cột không dùng và thử lại.";
                return View("Index", model);
            }

            var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 1;
            if (lastRow - 1 > MaxDataRows)
            {
                model.ErrorMessage = $"File chỉ được có tối đa {MaxDataRows} dòng dữ liệu.";
                return View("Index", model);
            }

            rows = [];
            for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
            {
                if (Enumerable.Range(1, ExpectedHeaders.Length)
                    .All(column => worksheet.Cell(rowNumber, column).IsEmpty()))
                {
                    continue;
                }

                rows.Add(ParseRow(worksheet, rowNumber));
            }
        }
        catch (Exception exception) when (
            exception is IOException or InvalidDataException or ArgumentException or
                OpenXmlPackageException or XmlException)
        {
            model.ErrorMessage = "Không thể đọc file Excel. Hãy kiểm tra file .xlsx và thử lại.";
            return View("Index", model);
        }

        if (rows.Count == 0)
        {
            model.ErrorMessage = "File không có dòng đặt phòng nào để kiểm tra.";
            return View("Index", model);
        }

        var roomTypes = await dbContext.RoomTypes
            .AsNoTracking()
            .Select(roomType => new { roomType.Id, roomType.Code })
            .ToListAsync();
        var roomTypeIds = roomTypes.ToDictionary(
            roomType => NormalizeCode(roomType.Code),
            roomType => roomType.Id,
            StringComparer.Ordinal);

        foreach (var row in rows)
        {
            if (row.RoomTypeCode.Length == 0)
            {
                AddError(row, "Vui lòng nhập mã hạng phòng.");
            }
            else if (!roomTypeIds.ContainsKey(row.RoomTypeCode))
            {
                AddError(row, $"Mã hạng phòng '{row.RoomTypeCode}' không tồn tại.");
            }
        }

        foreach (var duplicateGroup in rows
            .Where(row => row.Code.Length > 0)
            .GroupBy(row => row.Code, StringComparer.Ordinal)
            .Where(group => group.Count() > 1))
        {
            foreach (var row in duplicateGroup)
            {
                AddError(row, "Mã đặt phòng bị lặp trong file; tất cả dòng cùng mã cần được sửa.");
            }
        }

        var codes = rows
            .Where(row => row.IsValid)
            .Select(row => row.Code)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (codes.Length > 0)
        {
            var existingCodes = (await dbContext.Bookings
                    .AsNoTracking()
                    .Where(booking => codes.Contains(booking.Code))
                    .Select(booking => booking.Code)
                    .ToListAsync())
                .ToHashSet(StringComparer.Ordinal);

            foreach (var row in rows)
            {
                row.ExistsInDatabase = existingCodes.Contains(row.Code);
            }
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var cacheKey = GetCacheKey(userId, token);
        memoryCache.Set(cacheKey, rows, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = PreviewLifetime
        });

        return View("Index", new BookingImportViewModel
        {
            PreviewToken = token,
            Rows = rows
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(
        string? previewToken,
        DuplicateBookingBehavior? duplicateBehavior)
    {
        var preview = GetPreview(previewToken, out var userId);
        if (preview is null || string.IsNullOrWhiteSpace(userId))
        {
            return View("Index", new BookingImportViewModel
            {
                ErrorMessage = "Bản xem trước đã hết hạn hoặc không hợp lệ. Vui lòng tải file lên lại."
            });
        }

        var model = new BookingImportViewModel
        {
            PreviewToken = previewToken,
            Rows = preview,
            DuplicateBehavior = duplicateBehavior
        };
        if (duplicateBehavior is null || !Enum.IsDefined(duplicateBehavior.Value))
        {
            model.ErrorMessage = "Hãy chọn cách xử lý mã đặt phòng đã tồn tại.";
            return View("Index", model);
        }

        var validRows = preview.Where(row => row.IsValid).ToList();
        if (validRows.Count == 0)
        {
            model.ErrorMessage = "Không có dòng hợp lệ để ghi vào hệ thống.";
            return View("Index", model);
        }

        var roomTypes = await dbContext.RoomTypes
            .AsNoTracking()
            .Select(roomType => new { roomType.Id, roomType.Code })
            .ToListAsync();
        var roomTypeIds = roomTypes.ToDictionary(
            roomType => NormalizeCode(roomType.Code),
            roomType => roomType.Id,
            StringComparer.Ordinal);
        var missingRoomTypeRows = validRows
            .Where(row => !roomTypeIds.ContainsKey(row.RoomTypeCode))
            .ToList();
        if (missingRoomTypeRows.Count > 0)
        {
            model.Rows = CloneRows(preview);
            foreach (var row in model.Rows.Where(row =>
                         missingRoomTypeRows.Any(missing => missing.RowNumber == row.RowNumber)))
            {
                AddError(row, "Hạng phòng không còn tồn tại; vui lòng tải file lên lại sau khi sửa.");
            }

            model.ErrorMessage = "Danh mục hạng phòng đã thay đổi sau khi xem trước. Hãy kiểm tra các dòng lỗi.";
            return View("Index", model);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var codes = validRows.Select(row => row.Code).ToArray();
        var existingBookings = await dbContext.Bookings
            .Where(booking => codes.Contains(booking.Code))
            .ToDictionaryAsync(booking => booking.Code, StringComparer.Ordinal);

        var added = 0;
        var overwritten = 0;
        var skipped = 0;
        foreach (var row in validRows)
        {
            if (existingBookings.TryGetValue(row.Code, out var existingBooking))
            {
                if (duplicateBehavior == DuplicateBookingBehavior.Skip)
                {
                    skipped++;
                    continue;
                }

                UpdateBooking(existingBooking, row, roomTypeIds[row.RoomTypeCode]);
                overwritten++;
                continue;
            }

            dbContext.Bookings.Add(CreateBooking(row, roomTypeIds[row.RoomTypeCode]));
            added++;
        }

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
        memoryCache.Remove(GetCacheKey(userId, previewToken!));

        TempData["ImportMessage"] =
            $"Đã nhập xong: thêm {added}, ghi đè {overwritten}, bỏ qua {skipped}, " +
            $"dòng lỗi không ghi {model.InvalidRowCount}.";
        return RedirectToAction(nameof(Index));
    }

    private static BookingImportRowViewModel ParseRow(IXLWorksheet worksheet, int rowNumber)
    {
        var row = new BookingImportRowViewModel
        {
            RowNumber = rowNumber,
            Code = NormalizeCode(ReadCellText(worksheet.Cell(rowNumber, 1))),
            CustomerName = ReadCellText(worksheet.Cell(rowNumber, 2)),
            RoomTypeCode = NormalizeCode(ReadCellText(worksheet.Cell(rowNumber, 6))),
            CheckInDate = ParseDate(worksheet.Cell(rowNumber, 3)),
            CheckOutDate = ParseDate(worksheet.Cell(rowNumber, 4)),
            TotalPrice = ParseDecimal(worksheet.Cell(rowNumber, 5))
        };

        if (row.Code.Length == 0)
        {
            AddError(row, "Vui lòng nhập mã đặt phòng.");
        }
        else if (row.Code.Length > 20)
        {
            AddError(row, "Mã đặt phòng không được vượt quá 20 ký tự.");
        }

        if (row.CustomerName.Length == 0)
        {
            AddError(row, "Vui lòng nhập tên khách hàng.");
        }
        else if (row.CustomerName.Length > 150)
        {
            AddError(row, "Tên khách hàng không được vượt quá 150 ký tự.");
        }

        if (row.CheckInDate is null)
        {
            AddError(row, "Ngày nhận phòng không hợp lệ hoặc đang bị trống.");
        }

        if (row.CheckOutDate is null)
        {
            AddError(row, "Ngày trả phòng không hợp lệ hoặc đang bị trống.");
        }
        else if (row.CheckInDate.HasValue && row.CheckOutDate <= row.CheckInDate)
        {
            AddError(row, "Ngày trả phòng phải sau ngày nhận phòng.");
        }

        if (row.TotalPrice is null)
        {
            AddError(row, "Tổng tiền không phải số hợp lệ hoặc đang bị trống.");
        }
        else if (row.TotalPrice <= 0 || row.TotalPrice > 9999999999999999.99m)
        {
            AddError(row, "Tổng tiền phải lớn hơn 0 và không vượt quá giới hạn cho phép.");
        }

        return row;
    }

    private List<BookingImportRowViewModel>? GetPreview(string? token, out string? userId)
    {
        userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId) ||
            string.IsNullOrWhiteSpace(token) ||
            token.Length != 64 ||
            token.Any(character => !Uri.IsHexDigit(character)))
        {
            return null;
        }

        return memoryCache.TryGetValue(GetCacheKey(userId, token), out List<BookingImportRowViewModel>? rows)
            ? rows
            : null;
    }

    private static string GetCacheKey(string userId, string token) =>
        $"booking-import:{userId}:{token}";

    private static string ReadCellText(IXLCell cell) => cell.GetString().Trim();

    private static DateOnly? ParseDate(IXLCell cell)
    {
        if (cell.TryGetValue<DateTime>(out var dateTime))
        {
            return DateOnly.FromDateTime(dateTime);
        }

        var value = ReadCellText(cell);
        string[] formats = ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy"];
        return DateOnly.TryParseExact(
            value,
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date)
            ? date
            : null;
    }

    private static decimal? ParseDecimal(IXLCell cell)
    {
        if (cell.TryGetValue<decimal>(out var number))
        {
            return number;
        }

        return decimal.TryParse(
            ReadCellText(cell),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out number)
            ? number
            : null;
    }

    private static string NormalizeCode(string value) => value.Trim().ToUpperInvariant();

    private static void AddError(BookingImportRowViewModel row, string message)
    {
        if (!row.Errors.Contains(message, StringComparer.Ordinal))
        {
            row.Errors.Add(message);
        }
    }

    private static List<BookingImportRowViewModel> CloneRows(
        IEnumerable<BookingImportRowViewModel> rows)
    {
        return rows.Select(row => new BookingImportRowViewModel
        {
            RowNumber = row.RowNumber,
            Code = row.Code,
            CustomerName = row.CustomerName,
            CheckInDate = row.CheckInDate,
            CheckOutDate = row.CheckOutDate,
            TotalPrice = row.TotalPrice,
            RoomTypeCode = row.RoomTypeCode,
            ExistsInDatabase = row.ExistsInDatabase,
            Errors = [.. row.Errors]
        }).ToList();
    }

    private static Booking CreateBooking(BookingImportRowViewModel row, int roomTypeId)
    {
        return new Booking
        {
            Code = row.Code,
            CustomerName = row.CustomerName,
            CheckInDate = row.CheckInDate!.Value,
            CheckOutDate = row.CheckOutDate!.Value,
            TotalPrice = row.TotalPrice!.Value,
            RoomTypeId = roomTypeId
        };
    }

    private static void UpdateBooking(
        Booking booking,
        BookingImportRowViewModel row,
        int roomTypeId)
    {
        booking.CustomerName = row.CustomerName;
        booking.CheckInDate = row.CheckInDate!.Value;
        booking.CheckOutDate = row.CheckOutDate!.Value;
        booking.TotalPrice = row.TotalPrice!.Value;
        booking.RoomTypeId = roomTypeId;
    }
}
