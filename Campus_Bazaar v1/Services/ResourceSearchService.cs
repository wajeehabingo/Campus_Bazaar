using CampusBazaar.DSA.DataStructures;
using CampusBazaar.DSA.Models;
using CampusBazaar.DSA.Services;
using Campus_Bazaar_v1.DTOs;

namespace Campus_Bazaar_v1.Services
{
    public class ResourceSearchService
    {
        private readonly ResourceDiscoveryService _discoveryService;

        public ResourceSearchService()
        {
            var repository = new ResourceRepository();
            var titleTrie = new Trie();
            _discoveryService = new ResourceDiscoveryService(repository, titleTrie);
        }

        public static ResourceItem ToDsaItem(ResourceResponseDto dto)
        {
            ArgumentNullException.ThrowIfNull(dto);

            return new ResourceItem(
                dto.ResourceId,
                dto.Title ?? string.Empty,
                string.Empty,
                dto.Course ?? string.Empty,
                dto.FileType ?? string.Empty,
                "Campus User")
            {
                UploadDate = dto.UploadDate == default ? DateTime.Now : dto.UploadDate
            };
        }

        public List<ResourceItem> SearchByPrefix(IEnumerable<ResourceResponseDto> items, string? prefix)
        {
            ArgumentNullException.ThrowIfNull(items);

            foreach (var item in items)
            {
                if (item != null)
                {
                    _discoveryService.AddResource(ToDsaItem(item));
                }
            }

            if (string.IsNullOrWhiteSpace(prefix))
            {
                return [.. items.Where(i => i != null).Select(ToDsaItem)];
            }

            return _discoveryService.SearchByTitlePrefix(prefix);
        }
    }
}