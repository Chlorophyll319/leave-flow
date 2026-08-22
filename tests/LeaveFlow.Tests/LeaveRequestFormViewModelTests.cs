using System.ComponentModel.DataAnnotations;
using LeaveFlow.Models;
using LeaveFlow.Models.ViewModels;

namespace LeaveFlow.Tests;

// 這個 ViewModel 由 LeaveRequestsController 的 Create 與 Edit action 共用，
// 因此這裡的驗證測試同時涵蓋兩者的表單規則。
public class LeaveRequestFormViewModelTests
{
    private static IList<ValidationResult> Validate(LeaveRequestFormViewModel vm)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(vm, new ValidationContext(vm), results, validateAllProperties: true);
        return results;
    }

    private static LeaveRequestFormViewModel ValidFullDayRequest() => new()
    {
        EmployeeId = 1,
        LeaveType = LeaveType.Annual,
        StartDate = new DateOnly(2026, 8, 1),
        EndDate = new DateOnly(2026, 8, 1),
        Reason = "測試"
    };

    [Fact]
    public void Validate_FullDayValidRequest_HasNoErrors()
    {
        var results = Validate(ValidFullDayRequest());

        Assert.Empty(results);
    }

    [Theory]
    [InlineData(nameof(LeaveRequestFormViewModel.EmployeeId))]
    [InlineData(nameof(LeaveRequestFormViewModel.LeaveType))]
    [InlineData(nameof(LeaveRequestFormViewModel.StartDate))]
    [InlineData(nameof(LeaveRequestFormViewModel.EndDate))]
    [InlineData(nameof(LeaveRequestFormViewModel.Reason))]
    public void Validate_MissingRequiredField_ReportsErrorForThatField(string propertyName)
    {
        var vm = ValidFullDayRequest();
        typeof(LeaveRequestFormViewModel).GetProperty(propertyName)!.SetValue(vm, null);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(propertyName));
    }

    [Fact]
    public void Validate_EndDateBeforeStartDate_ReportsErrorOnEndDate()
    {
        var vm = ValidFullDayRequest();
        vm.StartDate = new DateOnly(2026, 8, 10);
        vm.EndDate = new DateOnly(2026, 8, 9);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndDate)));
    }

    [Fact]
    public void Validate_HourlyMissingStartTime_ReportsError()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.EndTime = new TimeOnly(10, 0);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.StartTime)));
    }

    [Fact]
    public void Validate_HourlyMissingEndTime_ReportsError()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 0);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_HourlyEndNotAfterStart_ReportsErrorOnEndTime()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 0);
        vm.EndTime = new TimeOnly(9, 0);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_HourlyValidRequest_HasNoErrors()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 0);
        vm.EndTime = new TimeOnly(10, 0);

        var results = Validate(vm);

        Assert.Empty(results);
    }

    [Fact]
    public void Validate_HourlySameDayFullyWithinLunchBreak_ReportsErrorOnEndTime()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(12, 0);
        vm.EndTime = new TimeOnly(13, 0);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(14)]
    public void Validate_HourlySameDayUnderFifteenMinutes_ReportsErrorOnEndTime(int minutes)
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 0);
        vm.EndTime = new TimeOnly(9, 0).AddMinutes(minutes);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_HourlySameDayEndTimeNotAlignedToGranularity_ReportsErrorOnEndTime()
    {
        // 09:00~09:15：時長 15 分鐘不是 30 分鐘的倍數，30 分鐘粒度限制上路後應直接擋在 EndTime，
        // 不必等到換算工時階段（取代舊版「恰好 15 分鐘應放行」的驗證方式）
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 0);
        vm.EndTime = new TimeOnly(9, 15);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_HourlySameDayFullyWithinLunchBreak_AlignedToGranularity_ReportsErrorOnEndTime()
    {
        // 12:00~12:30：兩端皆對齊 30 分鐘粒度，但整段落在午休內換算淨工時為 0，
        // 驗證即使符合粒度限制，換算工時下限仍是必要的第二道防線
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(12, 0);
        vm.EndTime = new TimeOnly(12, 30);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_HourlySameDayFullyOutsideWorkHours_ReportsErrorOnEndTime()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(19, 0);
        vm.EndTime = new TimeOnly(20, 0);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_HourlyCrossDayAdjacentTimesOutsideWorkWindow_ReportsErrorOnEndTime()
    {
        // 23:30(8/1) → 00:30(8/2)：兩端皆對齊 30 分鐘粒度，首尾時間都落在上班時段外，換算後為 0
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(23, 30);
        vm.EndDate = new DateOnly(2026, 8, 2);
        vm.EndTime = new TimeOnly(0, 30);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_HourlyCrossDayWithMiddleFullWorkdays_HasNoErrors()
    {
        // 23:30(8/1) → 00:30(8/4)：兩端皆對齊 30 分鐘粒度，首尾單獨換算皆為 0，
        // 但中間 8/2、8/3 為完整工作日（各 8 小時），驗證不會因首尾落在上班時段外
        // 就誤擋含中間完整工作日的跨日申請
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(23, 30);
        vm.EndDate = new DateOnly(2026, 8, 4);
        vm.EndTime = new TimeOnly(0, 30);

        var results = Validate(vm);

        Assert.Empty(results);
    }

    [Fact]
    public void Validate_HourlyStartTimeNotAlignedToGranularity_ReportsErrorOnStartTime()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 10);
        vm.EndTime = new TimeOnly(10, 0);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.StartTime)));
    }

    [Fact]
    public void Validate_HourlyEndTimeNotAlignedToGranularity_ReportsErrorOnEndTime()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 0);
        vm.EndTime = new TimeOnly(9, 50);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_HourlyBothTimesNotAlignedToGranularity_ReportsErrorsOnBothFields()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 10);
        vm.EndTime = new TimeOnly(9, 50);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.StartTime)));
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_HourlyEndTimeTamperedWithNonZeroSeconds_ReportsErrorOnEndTime()
    {
        // 模擬繞過前端 step 限制、直接送出帶秒數的竄改時間，驗證伺服器端不只靠前端 step 屬性把關
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 0);
        vm.EndTime = new TimeOnly(9, 30, 15);

        var results = Validate(vm);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(vm.EndTime)));
    }

    [Fact]
    public void Validate_FullDayModeIgnoresTimeGranularity_HasNoErrors()
    {
        // IsHourly=false 時不套用粒度規則，即使 StartTime/EndTime 帶有未對齊的殘值
        // （例如從小時制切回整天模式後表單欄位殘留舊值）
        var vm = ValidFullDayRequest();
        vm.IsHourly = false;
        vm.StartTime = new TimeOnly(9, 10);
        vm.EndTime = new TimeOnly(9, 40);

        var results = Validate(vm);

        Assert.Empty(results);
    }

    [Fact]
    public void Validate_HourlyTimesAlignedToThirtyMinutes_HasNoErrors()
    {
        var vm = ValidFullDayRequest();
        vm.IsHourly = true;
        vm.StartTime = new TimeOnly(9, 0);
        vm.EndTime = new TimeOnly(9, 30);

        var results = Validate(vm);

        Assert.Empty(results);
    }
}
