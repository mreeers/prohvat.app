using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MockQueryable.Moq;
using Moq;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;
using Xunit;

namespace ProhvatApp.Application.Tests.Sprint6;

public class VehicleCategorySeedTests
{
    [Fact]
    public void RequiredCategories_ContainNewBacklogDisciplinesWithCorrectSeasonAndMetric()
    {
        var required = VehicleCategorySeedData.RequiredCategories;

        required.Should().Contain(c => c.Name == "Сноуборд" && c.Season == SeasonType.Winter && c.Metric == MetricType.Kilometers);
        required.Should().Contain(c => c.Name == "Горные лыжи" && c.Season == SeasonType.Winter && c.Metric == MetricType.Kilometers);
        required.Should().Contain(c => c.Name == "Велосипед (MTB / Гравий)" && c.Season == SeasonType.Summer && c.Metric == MetricType.Kilometers);
        required.Should().Contain(c => c.Name == "Ролики" && c.Season == SeasonType.Summer && c.Metric == MetricType.Kilometers);
    }

    [Fact]
    public async Task EnsureCategoriesAsync_IsIdempotent_AddsOnlyMissingCategories()
    {
        var existing = new List<VehicleCategory>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Эндуро / Кросс",
                Season = SeasonType.Summer,
                Metric = MetricType.Hours
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Сноуборд",
                Season = SeasonType.Winter,
                Metric = MetricType.Kilometers
            }
        };
        var categoriesMock = existing.AsQueryable().BuildMockDbSet();
        categoriesMock.Setup(d => d.Add(It.IsAny<VehicleCategory>()))
            .Callback<VehicleCategory>(c => existing.Add(c));

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.VehicleCategories).Returns(categoriesMock.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var addedFirst = await VehicleCategorySeedData.EnsureCategoriesAsync(contextMock.Object);

        addedFirst.Should().Be(VehicleCategorySeedData.RequiredCategories.Count - 2);
        existing.Should().HaveCount(VehicleCategorySeedData.RequiredCategories.Count);
        existing.Select(c => c.Name).Should().OnlyHaveUniqueItems();
        existing.Select(c => c.Name).Should().Contain(new[]
        {
            "Сноуборд",
            "Горные лыжи",
            "Велосипед (MTB / Гравий)",
            "Ролики"
        });

        var addedSecond = await VehicleCategorySeedData.EnsureCategoriesAsync(contextMock.Object);

        addedSecond.Should().Be(0);
        existing.Should().HaveCount(VehicleCategorySeedData.RequiredCategories.Count);
        contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
