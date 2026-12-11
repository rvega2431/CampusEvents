using System.ComponentModel.DataAnnotations;
using CampusEvents.ViewModels;
using Xunit;

namespace CampusEvents.Tests;

public class EventInputTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void RejectsNonPositiveCapacity(int capacity)
    {
        var model = ValidInput();
        model.Capacity = capacity;

        Assert.Contains(Validate(model), error =>
            error.MemberNames.Contains(nameof(EventInputModel.Capacity)));
    }

    [Fact]
    public void RejectsEndBeforeStart()
    {
        var model = ValidInput();
        model.EndDateTime = model.StartDateTime!.Value.AddMinutes(-1);

        Assert.Contains(Validate(model), error =>
            error.MemberNames.Contains(nameof(EventInputModel.EndDateTime)));
    }

    [Fact]
    public void AcceptsValidEvent()
    {
        Assert.Empty(Validate(ValidInput()));
    }

    private static EventInputModel ValidInput()
    {
        var start = new DateTime(2030, 1, 15, 17, 0, 0);

        return new EventInputModel
        {
            Title = "Capstone Test Event",
            Description = "An event used to verify validation.",
            Location = "Campus Library",
            CategoryId = 1,
            StartDateTime = start,
            EndDateTime = start.AddHours(1),
            Capacity = 2
        };
    }

    private static List<ValidationResult> Validate(EventInputModel model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(
            model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }
}