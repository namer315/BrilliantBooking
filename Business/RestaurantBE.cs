using Data.DAO;
using Data.DTO;
using Data.Exceptions;
using Data.Localization;
using Data.Managers;
using Data.Search;
using Data.VO.Operations;
using Data.VO.Restaurant;
using System.Collections;

namespace Business;

public class RestaurantBE
{
    private readonly RestaurantDAO _dao;
    private readonly RestaurantPhotoDAO _restaurantPhotoDAO;

    public RestaurantBE()
        : this(new RestaurantDAO(), new RestaurantPhotoDAO())
    {
    }

    public RestaurantBE(RestaurantDAO dao, RestaurantPhotoDAO restaurantPhotoDAO)
    {
        _dao = dao ?? throw new ArgumentNullException(nameof(dao));
        _restaurantPhotoDAO = restaurantPhotoDAO ?? throw new ArgumentNullException(nameof(restaurantPhotoDAO));
    }

    public async Task<IList<RestaurantVO>> GetRestaurantLsitBy(RestaurantSH search)
    {
        return await GetRestaurantLsitBy(search, CancellationToken.None);
    }

    public async Task<IList<RestaurantVO>> GetRestaurantLsitBy(
        RestaurantSH search,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IList rawData = await _dao.GetRestaurantListBy(search, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        IList<RestaurantVO> restaurantList = new List<RestaurantVO>();
        bool returnedEntities = false;
        foreach (object item in rawData)
        {
            if (item is RestaurantVO entity)
            {
                restaurantList.Add(entity);
                returnedEntities = true;
                continue;
            }

            if (item is not object[] row)
            {
                continue;
            }

            int index = 0;
            RestaurantVO restaurant = new RestaurantVO();
            restaurant.Id = (Guid)row[index++];
            restaurant.Name = Convert.ToString(row[index++]);
            restaurant.Location = Convert.ToString(row[index++]);
            restaurant.Address = Convert.ToString(row[index++]);
            restaurant.Badge = Convert.ToString(row[index++]);
            restaurant.Description = Convert.ToString(row[index++]);
            restaurant.Parking = Convert.ToString(row[index++]);
            restaurant.PriceLevel = Convert.ToInt16(row[index++]);

            if (row[index] is not null)
            {
                restaurant.Owner = new RestaurantOwnerVO();
                restaurant.Owner.Id = (Guid)row[index++];
                restaurant.Owner.Name = Convert.ToString(row[index++]);
            }
            restaurantList.Add(restaurant);
        }

        if (returnedEntities)
        {
            await GetRestaurantPhotos(restaurantList, search);
        }
        else
        {
            foreach (RestaurantVO restaurant in restaurantList)
            {
                await GetRestaurantPhotos(restaurant, search);
            }
        }

        return restaurantList;
    }

    public async Task<RestaurantVO> GetRestaurantForDisplayBy(Guid id)
        => await _dao.GetRestaurantForDisplayBy(id);

    public async Task<RestaurantPhotoVO> GetRestaurantPhotoBy(Guid id)
        => await new RestaurantPhotoDAO().GetRestaurantPhotoBy(id);

    private async Task GetRestaurantPhotos(IList<RestaurantVO> restaurants, RestaurantSH search)
    {
        IList rawData = await _restaurantPhotoDAO.GetRestaurantPhotos(restaurants);
        Dictionary<Guid, RestaurantVO> restaurantsById = restaurants.ToDictionary(x => x.Id);
        Dictionary<Guid, int> photoCounts = restaurants.ToDictionary(x => x.Id, _ => 0);

        foreach (object[] row in rawData)
        {
            Guid restaurantId = (Guid)row[2];
            if (!restaurantsById.TryGetValue(restaurantId, out RestaurantVO restaurant)
                || photoCounts[restaurantId] >= 5)
            {
                continue;
            }

            RestaurantPhotoVO restaurantPhoto = new RestaurantPhotoVO
            {
                Id = (Guid)row[0],
                Sequence = Convert.ToInt16(row[1]),
                Restaurant = restaurant
            };

            restaurant.PhotoList.Add(restaurantPhoto);
            photoCounts[restaurantId]++;
        }

        search.OnChange?.Invoke();
    }

    private async Task GetRestaurantPhotos(RestaurantVO restaurant , RestaurantSH search)
    {
        IList rawData = await _restaurantPhotoDAO.GetRestaurantPhotos(restaurant);
        int index = 0;
        //IList<RestaurantVO> restaurantList = GetSampleRestaurantList();
        foreach (object[] row in rawData)
        {
            index = 0;
            RestaurantPhotoVO restaurantPhoto = new RestaurantPhotoVO();
            restaurantPhoto.Id = (Guid)row[index++];
            restaurantPhoto.Photo = (byte[])row[index++];
            restaurantPhoto.Sequence = Convert.ToInt16(row[index++]);
            restaurantPhoto.Restaurant = restaurant;

            restaurant.PhotoList.Add(restaurantPhoto);
        }
        search.OnChange?.Invoke();
    }

    private IList<RestaurantVO> GetSampleRestaurantList()
    {
        return new List<RestaurantVO>
        {
            new RestaurantVO
            {
                Id = Guid.Empty,
                Slug = "ocean-grill-raw-bar", Name = "Ocean Grill & Raw Bar",
                CuisineList = new List<RestaurantCuisineVO> { new RestaurantCuisineVO { Cuisine = new CuisineVO { Name = "Seafood" } } }, PriceLevel = 3,
                Rating = 4.9m, ReviewsCount = 420,
                Location = "V&A Waterfront, Cape Town", Address = "10 Breakwater Blvd, V&A Waterfront, Cape Town, 8001",
                CrossStreet = "Dock Road & Pierhead",
                ImageUrl = "https://images.unsplash.com/photo-1517248135467-4c7edcad34c4?auto=format&fit=crop&w=800&q=80",
                Badge = "Michelin Guide 2026",
                Description = "Panoramic oceanfront views serving fresh line-caught oysters, prime dry-aged seafood, and handcrafted coastal cocktails.",
                DressCode = "Smart Casual", Parking = "Complimentary Valet at Victoria Mall", Corkage = "R150 per bottle",
                FloorList = new List<FloorVO> { new FloorVO { Name = "Main floor", TableList = GetTableList(25) } }
            },
            new RestaurantVO
            {
                Id = Guid.Empty,
                Slug = "le-petit-manoir", Name = "Le Petit Manoir",
                CuisineList = new List<RestaurantCuisineVO> { new RestaurantCuisineVO { Cuisine = new CuisineVO { Name = "French" } } }, PriceLevel = 4,
                Rating = 4.95m, ReviewsCount = 310,
                Location = "Franschhoek Valley", Address = "54 Huguenot Rd, Franschhoek, 7690",
                CrossStreet = "Main Road & Boucheron Street",
                ImageUrl = "https://images.unsplash.com/photo-1550966871-3ed3cdb5ed0c?auto=format&fit=crop&w=800&q=80",
                Badge = "World's 50 Best",
                Description = "Sophisticated modern French gastronomy using local artisanal produce paired with fine Cape Winelands vintages.",
                DressCode = "Formal / Elegant", Parking = "Private Estate Parking", Corkage = "R250 per bottle",
                FloorList = new List<FloorVO> { new FloorVO { Name = "Main floor", TableList = GetTableList(15) } }
            },
            new RestaurantVO
            {
                Id = Guid.Empty,
                Slug = "kuro-omakase", Name = "Kuro Omakase",
                CuisineList = new List<RestaurantCuisineVO> { new RestaurantCuisineVO { Cuisine = new CuisineVO { Name = "Japanese" } } }, PriceLevel = 4,
                Rating = 4.88m, ReviewsCount = 195,
                Location = "Camps Bay, Cape Town", Address = "88 Victoria Rd, Camps Bay, Cape Town, 8005",
                CrossStreet = "Victoria Rd & Argyle",
                ImageUrl = "https://images.unsplash.com/photo-1579027989536-b7b1f875659b?auto=format&fit=crop&w=800&q=80",
                Badge = "Chef's Table",
                Description = "An intimate 14-seat counter Omakase experience featuring air-flown Tokyo market seafood and sake pairings.",
                DressCode = "Smart Casual", Parking = "Underground Bay Parking", Corkage = "No outside bottles",
                FloorList = new List<FloorVO> { new FloorVO { Name = "Main floor", TableList = GetTableList(18) } }
            },
            new RestaurantVO
            {
                Id = Guid.Empty,
                Slug = "la-trattoria-del-sol", Name = "La Trattoria del Sol",
                CuisineList = new List<RestaurantCuisineVO> { new RestaurantCuisineVO { Cuisine = new CuisineVO { Name = "Italian" } } }, PriceLevel = 2,
                Rating = 4.76m, ReviewsCount = 512,
                Location = "Constantia Upper", Address = "12 Constantia Main Rd, Constantia, 7806",
                CrossStreet = "Spaanschemat River Rd",
                ImageUrl = "https://images.unsplash.com/photo-1555396273-367ea4eb4db5?auto=format&fit=crop&w=800&q=80",
                Badge = "Top Terrace",
                Description = "Sunlit olive garden dining featuring hand-rolled woodfired pizzas, fresh pasta, and romantic courtyard tables.",
                DressCode = "Casual / Family", Parking = "On-site Lot", Corkage = "R100 per bottle",
                FloorList = new List<FloorVO> { new FloorVO { Name = "Main floor", TableList = GetTableList(20) } }
            },
            new RestaurantVO
            {
                Id = Guid.Empty,
                Slug = "the-botanical-table", Name = "The Botanical Table",
                CuisineList = new List<RestaurantCuisineVO> { new RestaurantCuisineVO { Cuisine = new CuisineVO { Name = "Farm-to-Table" } } }, PriceLevel = 3,
                Rating = 4.82m, ReviewsCount = 240,
                Location = "Kirstenbosch Estate", Address = "Rhodes Dr, Newlands, Cape Town, 7735",
                CrossStreet = "Kirstenbosch Gate 2",
                ImageUrl = "https://images.unsplash.com/photo-1414235077428-338989a2e8c0?auto=format&fit=crop&w=800&q=80",
                Badge = "Sustainable Winner",
                Description = "Organic greenhouse cuisine surrounded by flora, featuring hyper-seasonal zero-waste tasting menus.",
                DressCode = "Smart Casual", Parking = "Estate Gate Parking", Corkage = "R120 per bottle",
                FloorList = new List<FloorVO> { new FloorVO { Name = "Main floor", TableList = GetTableList(10) } }
            }
        };
    }

    public IList<TableVO> GetTableList(int v)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(v);

        string[] zones = { "Indoor" , "Terrace" , "Bar" , "Private Room" };
        string[] statuses = { "Available" , "Selected" , "Reserved" };

        IList<TableVO> tables = new List<TableVO>(v);

        for (int i = 0 ; i < v ; i++)
        {
            int seats = Random.Shared.Next(2 , 9);

            tables.Add(new TableVO
            {
                Name = $"T{i + 1}" ,
                GuestCount = seats ,
                //Capacity = seats ,
                //Zone = zones[Random.Shared.Next(zones.Length)] ,
                //Status = statuses[Random.Shared.Next(statuses.Length)]
            });
        }

        return tables;
    }
    public async Task<RestaurantVO> Persist(RestaurantVO restaurant)
    {
        //await Task.Delay(1000 * 5);
        await Validation(restaurant);

        return await _dao.Merge(restaurant);
    }

    private async Task Validation(RestaurantVO restaurant)
    {
        if (string.IsNullOrEmpty(restaurant.Name))
            throw new AppException(ErrorCode.FieldIsRequired , Resources.Name);

        if (string.IsNullOrEmpty(restaurant.Address))
            throw new AppException(ErrorCode.FieldIsRequired , Resources.Address);

        RebindPhotoSequence(restaurant);
        foreach (FloorVO floor in restaurant.FloorList)
        {
            floor.Restaurant = restaurant;
            foreach (TableVO table in floor.TableList)
            {
                table.Floor = floor;
            }
        }

        CuisineBE cuisineBE = new();
        foreach (RestaurantCuisineVO restaurantCuisine in restaurant.CuisineList)
        {
            try
            {
                if(restaurantCuisine.Cuisine.Id == Guid.Empty)
                    await cuisineBE.Persist(restaurantCuisine.Cuisine);
            }
            catch(Exception ex)
            {
                restaurant.CuisineList.Remove(restaurantCuisine);
            }
        }
    }
    public void RemovePhoto(RestaurantVO restaurant, int index)
    {
        if (index < 0 || index >= restaurant.PhotoList.Count)
            return;

        restaurant.PhotoList.RemoveAt(index);
        RebindPhotoSequence(restaurant);
    }

    public void RebindPhotoSequence(RestaurantVO restaurant)
    {
        int sequence = 1;

        foreach (RestaurantPhotoVO photo in restaurant.PhotoList)
        {
            photo.Sequence = sequence++;
        }
    }

    public void AddPhotos(RestaurantVO restaurant , IEnumerable<FileDTO> files)
    {
        foreach (FileDTO file in files)
        {
            restaurant.PhotoList.Add(new RestaurantPhotoVO
            {
                Name = file.Name ,
                Photo = file.File ,
                Sequence = restaurant.PhotoList.Count + 1 ,
                Restaurant = restaurant
            });
        }
    }
    public static int index = 0;
    public async Task<RestaurantVO> GetNew()
    {
        RestaurantVO restaurant = new RestaurantVO();
        //RestaurantVO restaurant = GetSampleRestaurantList()[index++];
        //restaurant.CuisineList[0].Restaurant = restaurant;
        //RestaurantPhotoVO restaurantPhoto = new RestaurantPhotoVO
        //{
        //    Name = restaurant.Name ,
        //    Photo = await GetImageBytesAsync(restaurant.ImageUrl) ,
        //    Restaurant = restaurant
        //};

        //restaurant.PhotoList.Add(restaurantPhoto);
        //await Task.Delay(1000 * 5);

        restaurant.Owner = UserSessionManager.CurrentUser.Owner;
        restaurant.OpeningHourList = new[]
            {
                DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
                DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
            }
            .Select(day => new RestaurantHourVO
            {
                Day = day ,
                OpenTime = new TimeOnly(12 , 0) ,
                CloseTime = new TimeOnly(22 , 0) ,
                Restaurant = restaurant
            })
            .ToList();
        // add a floor with a table for new restaurant
        FloorVO floor = new FloorVO()
        {
            Name = "floor 1" ,
            Restaurant = restaurant ,

        };

        floor.TableList.Add(new TableVO()
        {
            Name = "Table 1" ,
            Floor = floor
        });

        restaurant.FloorList.Add(floor);

        return restaurant;
    }
    public static async Task<byte[]> GetImageBytesAsync(string imageUrl)
    {
        using HttpClient client = new();

        return await client.GetByteArrayAsync(imageUrl);
    }

    public async Task<IList<RestaurantVO>> GetResturantList()
    {
        IList rawData = await _dao.GetResturantList();

        IList<RestaurantVO> restaurantList = new List<RestaurantVO>();
        int index;
        foreach (object[] row in rawData)
        {
            index = 0;
            RestaurantVO restaurant = new RestaurantVO();
            restaurant.Id = (Guid)row[index++];
            restaurant.Name = Convert.ToString(row[index++]);

            restaurantList.Add(restaurant);
        }

        return restaurantList;
    }

    public async Task AddNewCuisineToRestaurant(RestaurantVO restaurant , IList<CuisineVO> cuisineList , string name)
    {
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new Exception("Enter a cuisine name.");
        if (cuisineList.Any(cuisine => string.Equals(cuisine.Name.Trim() , name , StringComparison.OrdinalIgnoreCase)))        
            throw new Exception("That cuisine is already available. Select it from the list.");
        

        if ((await new CuisineDAO().GetByName(name)) is CuisineVO cuisine)
        {
            if (restaurant.CuisineList.FirstOrDefault(rc => rc.Cuisine?.Id == cuisine.Id) is null)
            {
                restaurant.CuisineList.Add(new RestaurantCuisineVO
                {
                    Restaurant = restaurant ,
                    Cuisine = cuisine
                });
            }

            //return cuisine;
        }
        else
        {
            CuisineVO newCuisine = new CuisineBE().GetNew(name);
            restaurant.CuisineList.Add(new RestaurantCuisineVO
            {
                Restaurant = restaurant ,
                Cuisine = newCuisine
            });

            cuisineList.Add(newCuisine);

            //return null;
        }
    }
}
