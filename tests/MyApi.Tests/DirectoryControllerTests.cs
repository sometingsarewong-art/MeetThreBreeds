using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace MyApi.Tests;

public class DirectoryControllerTests
{
    private readonly IListingStore store = Substitute.For<IListingStore>();
    private readonly Dog dog = new("beagle", "Max", "Beirut", "Male", 3,
        "Friendly", "owner@example.com", PublishEmail: true);

    [Fact]
    public void GetListings_ReturnsStoredListings()
    {
        var controller = new DirectoryController(store);
        var listing = new Listing(Guid.NewGuid(), dog);
        store.All().Returns(new[] { listing });

        var result = controller.GetListings();

        Assert.Equal(listing, Assert.Single(result));
    }

    [Fact]
    public void Publish_WithoutEmailConsent_RejectsListingWithoutSaving()
    {
        var controller = new DirectoryController(store);

        var result = controller.Publish(dog with { PublishEmail = false });

        Assert.IsType<BadRequestObjectResult>(result);
        store.DidNotReceive().Add(Arg.Any<Entry>());
    }

    [Fact]
    public void Publish_ValidDog_SavesOnceAndReturnsCreated()
    {
        var controller = new DirectoryController(store);

        var result = controller.Publish(dog);

        Assert.Equal(201, Assert.IsType<ObjectResult>(result).StatusCode);
        store.Received(1).Add(Arg.Is<Entry>(entry => entry.Listing.Dog == dog));
    }
}
