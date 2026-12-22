using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

public record Breed(string Id, string Name, string Group, string Description, string Photo);
public record Dog(
    [Required] string Breed,
    [Required, StringLength(40)] string Name,
    [Required, StringLength(60)] string City,
    [RegularExpression("Male|Female"), Required] string Sex,
    [Range(2, 30)] int Age,
    [Required, StringLength(400)] string Notes,
    [Required, EmailAddress, StringLength(200)] string Email,
    bool PublishEmail);
public record Listing(Guid Id, Dog Dog);
public record Entry(Listing Listing, string RemovalHash);

[ApiController]
[Route("api")]
public class DirectoryController(IListingStore store) : ControllerBase
{
	private static readonly Breed[] Breeds =
	[
	    new("golden-retriever", "Golden Retriever", "Sporting", "A Scottish retriever with a playful streak and a history of field and assistance work.", "retriever-golden/pxl_20220311_055611129.mp_3.jpg"),
	new("beagle", "Beagle", "Hound", "Bred to follow scents in packs, these cheerful hounds often enjoy company.", "beagle/1374053345_milo.jpg"),
	new("border-collie", "Border Collie", "Herding", "A quick learner with a strong work drive that thrives on regular activity and mental challenges.", "collie-border/n02106166_1460.jpg"),
	new("labrador-retriever", "Labrador Retriever", "Sporting", "An outgoing, energetic companion known for a friendly disposition and enthusiasm for retrieving.", "labrador/n02099712_6421.jpg"),
	new("poodle-standard", "Standard Poodle", "Non-Sporting", "An athletic, curly-coated companion and the largest of the three Poodle varieties.", "poodle-standard/n02113799_311.jpg"),
	new("dachshund", "Dachshund", "Hound", "An alert, bold hound with a long body and short legs. Coats can be smooth, long or wiry.", "dachshund/dachshund-1018409_640.jpg")
	];

	[HttpGet("breeds")]
	public IEnumerable<Breed> GetBreeds() => Breeds;

	[HttpGet("listings")]
	public IEnumerable<Listing> GetListings() => store.All();

	[HttpPost("listings")]
	[RequestSizeLimit(8192)]
	public IActionResult Publish(Dog dog)
	{
		if (!dog.PublishEmail || !Breeds.Any(b => b.Id == dog.Breed) ||
		    !System.Net.Mail.MailAddress.TryCreate(dog.Email, out var address) ||
		    address.Address != dog.Email || dog.Email.Any(char.IsWhiteSpace))
			return BadRequest("Choose a listed breed and confirm a valid public email.");

		var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
		var listing = new Listing(Guid.NewGuid(), dog);
		store.Add(new Entry(listing, Hash(code)));
		return StatusCode(201, new { listing, removalCode = code });
	}

	[HttpDelete("listings/{id:guid}")]
	public IActionResult Remove(Guid id, [FromHeader(Name = "X-Removal-Code"), Required] string code)
	    => store.Remove(id, Hash(code)) ? NoContent() : NotFound();

	private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}

// Single-process storage outside the public web root.
public class ListingStore(IWebHostEnvironment environment) : IListingStore
{
	private readonly string file = Path.Combine(environment.ContentRootPath, "App_Data", "listings.json");
	private readonly object gate = new();

	private List<Entry> Read() => File.Exists(file)
	    ? JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(file)) ?? throw new InvalidDataException()
	    : [];

	private void Save(List<Entry> entries)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(file)!);
		File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(entries));
		File.Move(file + ".tmp", file, true);
	}

	public Listing[] All()
	{
		lock (gate) return Read().Select(e => e.Listing).ToArray();
	}

	public void Add(Entry entry)
	{
		lock (gate) Save([entry, .. Read()]);
	}

	public bool Remove(Guid id, string hash)
	{
		lock (gate)
		{
			var entries = Read();
			if (entries.RemoveAll(e => e.Listing.Id == id && e.RemovalHash == hash) == 0) return false;
			Save(entries);
			return true;
		}
	}
}
