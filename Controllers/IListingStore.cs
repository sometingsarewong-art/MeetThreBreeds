public interface IListingStore
{
    Listing[] All();
    void Add(Entry entry);
    bool Remove(Guid id, string hash);
}
