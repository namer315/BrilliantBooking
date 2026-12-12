using BrilliantBooking.Common;
using BrilliantBooking.Components.Shared;
using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.DTO;
using Data.DTO.Common;
using Data.VO;
using Data.VO.Location;
using Data.VO.Operations;
using Data.VO.Restaurant;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using System.ComponentModel.DataAnnotations;
using static Data.VO.MenuVO;

namespace BrilliantBooking.Components.Pages;

[NavigationRoute(NavigationRoutes.Resturant)]
[RouteAccess(UserVO.UserType.Owner , UserVO.UserType.Management)]
public partial class PageRestaurant
{
    private RestaurantVO Restaurant = new RestaurantVO();
    private RestaurantFDM _fdm = new RestaurantFDM();

    [Inject] public SiteService SiteService { get; set; }

    private IList<CountryVO> CountryList { get; set; } = new List<CountryVO>();
    private IList<CityVO> CityList { get; set; } = new List<CityVO>();
    private Guid SelectedCountryId { get; set; }
    private Guid SelectedCityId { get; set; }
    private bool IsLoadingCities { get; set; }
    protected bool IsDetectingLocation { get; set; }

    protected const string InputClass = "w-full rounded-xl border border-white/60 dark:border-white/10 bg-white/60 dark:bg-stone-900/60 backdrop-blur-md px-4 py-2.5 text-sm text-stone-900 dark:text-stone-100 placeholder:text-stone-400 focus:outline-none focus-visible:ring-2 focus-visible:ring-apple-blue";

    protected static readonly string[] StepTitles = ["Basics" , "Location" , "Hours" , "Photos" , "Tables" , "Review"];
    protected IList<string> CuisineOptions { get; set; } = new List<string>();
    protected IList<CuisineVO> CuisineList { get; set; } = new List<CuisineVO>();
    protected Dictionary<string , string> Errors { get; } = new();
    protected List<string> SubmitErrors { get; } = new();
    protected int CurrentStep { get; set; }
    protected bool Submitted { get; set; }
    protected string SubmittedName { get; set; } = string.Empty;
    protected int SelectedPhotoIndex { get; set; }

    private CuisineCreatePanel CuisineCreatePanel { get; set; }
    protected bool IsAddingCuisine { get; set; }

    protected TableVO NewTable { get; set; } = new();
    protected int EditingTableIndex { get; set; } = -1;
    protected bool IsEditingTable => EditingTableIndex >= 0;
    protected FloorFormVO NewFloor { get; set; } = new();
    protected int EditingFloorIndex { get; set; } = -1;
    protected bool IsEditingFloor => EditingFloorIndex >= 0;
    protected bool IsAddingFloor { get; set; }
    protected int SelectedFloorIndex { get; set; }
    protected int ConfirmDeleteFloorIndex { get; set; } = -1;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            await InitializeComponents().ShowProcessing(this);
            await beginEdit();
            await InitializeLocationSelection();
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    private async Task InitializeComponents()
    {
        CountryList = await _fdm.GetCountryList();

        CuisineList = await _fdm.GetCuisineList();
        //CuisineOptions = CuisineList.Select(cuisine => cuisine.Name).ToList();
    }

    protected async Task CreateCuisine(CuisineCreateArgs args)
    {
        try
        {
            await _fdm.AddNewCuisineToRestaurant(Restaurant , CuisineList , args.NewCuisineName);
        }
        catch (Exception ex)
        {
            args.CuisineFeedback = ex.Message;
            args.CuisineFeedbackIsError = true;
            //ShowException(ex);
        }
        //CuisineList.Add(cuisine);
        /*string name = args.NewCuisineName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            args.CuisineFeedback = "Enter a cuisine name.";
            args.CuisineFeedbackIsError = true;
            return;
        }

        if (CuisineList.Any(cuisine => string.Equals(cuisine.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            args.CuisineFeedback = "That cuisine is already available. Select it from the list.";
            args.CuisineFeedbackIsError = true;
            return;
        }


        try
        {
            CuisineVO cuisine = new CuisineVO() { Name = name };
            Restaurant.CuisineList.Add(new RestaurantCuisineVO
            {
                Restaurant = Restaurant,
                Cuisine = cuisine
            });

            CuisineList.Add(cuisine);

            //CuisineList = CuisineList.Append(cuisine)
            //    .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            //    .ToList();
            //CuisineOptions = CuisineList.Select(item => item.Name).ToList();
            //ToggleCuisine(cuisine);
            //args.NewCuisineName = string.Empty;
            //args.CuisineFeedback = "Cuisine added and selected.";
            //args.CuisineFeedbackIsError = false;
        }
        catch (InvalidOperationException)
        {
            args.CuisineFeedback = "That cuisine already exists. Select it from the list.";
            args.CuisineFeedbackIsError = true;
        }
        catch (Exception ex)
        {
            args.CuisineFeedback = "Unable to add this cuisine right now. Please try again.";
            args.CuisineFeedbackIsError = true;
            ShowException(ex);
        }*/
    }

    private async Task InitializeLocationSelection()
    {
        SelectedCityId = Restaurant.City?.Id ?? Guid.Empty;
        SelectedCountryId = Restaurant.City?.Country?.Id ?? Guid.Empty;

        if (SelectedCountryId != Guid.Empty)
        {
            await LoadCities(SelectedCountryId).ShowProcessing(this);
        }
    }

    private async Task OnCountryChanged()
    {
        Restaurant.City = null;
        SelectedCityId = Guid.Empty;
        CityList = new List<CityVO>();

        if (SelectedCountryId != Guid.Empty)
        {
            await LoadCities(SelectedCountryId).ShowProcessing(this); ;
        }
    }

    private void OnCityChanged()
    {
        Restaurant.City = CityList.FirstOrDefault(city => city.Id == SelectedCityId);
    }

    protected async Task UseCurrentLocation()
    {
        if (IsDetectingLocation)
        {
            return;
        }

        IsDetectingLocation = true;

        try
        {
            CityVO city = await SiteHelper.GetCity(JS, OnLocation: (x) =>
            {
                if (x.Address is null || string.IsNullOrEmpty(x.Address.Area))
                    return;
                Restaurant.Location = $"{x.Address.Area}, {x.Address.City}";
                Restaurant.Address = x.Address.FullAddress;
            });
            await SetCity(city);
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
        finally
        {
            IsDetectingLocation = false;
        }
    }

    private async Task LoadCities(Guid countryId)
    {
        IsLoadingCities = true;

        try
        {
            CityList = await _fdm.GetCityList(countryId).ShowProcessing(this); ;
        }
        finally
        {
            IsLoadingCities = false;
        }
    }

    private async Task beginEdit()
    {
        if (GetEntityId() is Guid id && id != Guid.Empty)
        {
            Restaurant = await _fdm.GetRestaurantBy(id).ShowProcessing(this);
        }
        else
        {
            Restaurant = await _fdm.GetNew().ShowProcessing(this);

            await UseCurrentLocation();
            //SiteService.OnSearch = async () =>
            //{
            //    try
            //    {
            //        await SetCity(SiteService.City);
            //    }
            //    catch (Exception ex)
            //    {

            //    }
            //};

        }
    }

    private async Task SetCity(CityVO city)
    {
        if (city is null)
            return;

        SelectedCountryId = city?.Country?.Id ?? Guid.Empty;
        await OnCountryChanged();
        Restaurant.City = city;
        SelectedCityId = city?.Id ?? Guid.Empty;
        StateHasChanged();
    }

    protected string? ErrorText(string key) => Errors.GetValueOrDefault(key);

    protected void Next()
    {
        if (ValidateStep(CurrentStep))
        {
            CurrentStep++;
        }
    }

    protected void Back()
    {
        Errors.Clear();
        if (CurrentStep > 0)
        {
            CurrentStep--;
        }
    }

    protected void GoTo(int step)
    {
        if (step < CurrentStep || Restaurant.Id != Guid.Empty)
        {
            Errors.Clear();
            CurrentStep = step;
        }
    }

    protected async Task OnPhotosSelected(InputFileChangeEventArgs e)
    {
        try
        {
            await Task.Run(async () =>
            {
                IList<FileDTO> files = await e.ToFileList(50);

                _fdm.AddPhotos(Restaurant , files);
                SelectedPhotoIndex = 0;
                await InvokeAsync(StateHasChanged);
            }).ShowProcessing(this);
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    protected async Task HandleFormSubmit()
    {
        if (CurrentStep == StepTitles.Length - 1 || Restaurant.Id != Guid.Empty)
        {
            await endEdit();
        }
        else
        {
            Next();
        }
    }

    protected void SelectPhoto(int index) =>
        SelectedPhotoIndex = Math.Clamp(index , 0 , Math.Max(Restaurant.PhotoList.Count - 1 , 0));

    private bool IsMain(RestaurantPhotoVO photo) => photo.Sequence == 1;

    private void SetMainPhoto(int index)
    {
        if (index < 0 || index >= Restaurant.PhotoList.Count)
        {
            return;
        }

        var photo = Restaurant.PhotoList[index];
        Restaurant.PhotoList.RemoveAt(index);
        Restaurant.PhotoList.Insert(0 , photo);
        _fdm.RebindPhotoSequence(Restaurant);
        SelectedPhotoIndex = 0;
    }

    private void DeletePhoto(int index)
    {
        if (index < 0 || index >= Restaurant.PhotoList.Count)
        {
            return;
        }

        _fdm.RemovePhoto(Restaurant , index);
        SelectedPhotoIndex = Math.Clamp(SelectedPhotoIndex , 0 , Math.Max(Restaurant.PhotoList.Count - 1 , 0));
    }

    #region Floor tab
    protected void AddFloor()
    {
        Errors.Clear();
        NewFloor = new FloorFormVO();
        EditingFloorIndex = -1;
        IsAddingFloor = true;
    }

    protected void EditFloor(int index)
    {
        if (index < 0 || index >= Restaurant.FloorList.Count)
        {
            return;
        }

        var floor = Restaurant.FloorList[index];
        Errors.Clear();
        NewFloor = new FloorFormVO { Name = floor.Name , Description = floor.Description };
        EditingFloorIndex = index;
        IsAddingFloor = false;
    }

    protected void SaveFloor()
    {
        Errors.Clear();
        if (!ValidateFloor(NewFloor))
        {
            return;
        }

        var name = NewFloor.Name.Trim();
        var description = string.IsNullOrWhiteSpace(NewFloor.Description) ? null : NewFloor.Description.Trim();

        if (IsEditingFloor)
        {
            var floor = Restaurant.FloorList[EditingFloorIndex];
            floor.Name = name;
            floor.Description = description;
        }
        else
        {
            Restaurant.FloorList.Add(new FloorVO
            {
                Restaurant = Restaurant ,
                Name = name ,
                Description = description
            });
            SelectedFloorIndex = Restaurant.FloorList.Count - 1;
        }

        CancelFloorEdit();
    }

    protected void CancelFloorEdit()
    {
        NewFloor = new FloorFormVO();
        EditingFloorIndex = -1;
        IsAddingFloor = false;
        foreach (var key in Errors.Keys.Where(k => k.StartsWith("floor-")).ToList())
        {
            Errors.Remove(key);
        }
    }

    protected void SelectFloor(int index)
    {
        if (index < 0 || index >= Restaurant.FloorList.Count)
        {
            return;
        }

        if (index != SelectedFloorIndex)
        {
            CancelEdit();
        }

        SelectedFloorIndex = index;
        ConfirmDeleteFloorIndex = -1;
    }

    protected void RequestDeleteFloor(int index) => ConfirmDeleteFloorIndex = index;

    protected void CancelDeleteFloor() => ConfirmDeleteFloorIndex = -1;

    protected void ConfirmDeleteFloor(int index)
    {
        if (index < 0 || index >= Restaurant.FloorList.Count)
        {
            return;
        }

        Restaurant.FloorList.RemoveAt(index);
        ConfirmDeleteFloorIndex = -1;
        CancelEdit();

        if (Restaurant.FloorList.Count == 0)
        {
            SelectedFloorIndex = 0;
        }
        else if (index < SelectedFloorIndex)
        {
            SelectedFloorIndex--;
        }
        else if (index == SelectedFloorIndex)
        {
            SelectedFloorIndex = Math.Min(SelectedFloorIndex , Restaurant.FloorList.Count - 1);
        }
    }

    private bool ValidateFloor(FloorFormVO floor)
    {
        var results = new List<ValidationResult>();
        if (!Validator.TryValidateObject(floor , new ValidationContext(floor) , results , validateAllProperties: true))
        {
            foreach (var result in results)
            {
                var member = result.MemberNames.FirstOrDefault() ?? string.Empty;
                Errors[$"floor-{member}"] = result.ErrorMessage ?? "Invalid value.";
            }
        }

        return Errors.Count == 0;
    }
    #endregion

    #region Table tab
    protected FloorVO? SelectedFloor =>
        SelectedFloorIndex >= 0 && SelectedFloorIndex < Restaurant.FloorList.Count
            ? Restaurant.FloorList[SelectedFloorIndex]
            : null;

    protected void AddTable()
    {
        Errors.Clear();
        if (SelectedFloor is null || !ValidateTable(NewTable))
        {
            return;
        }

        var table = new TableVO
        {
            Name = NewTable.Name.Trim() ,
            GuestCount = NewTable.GuestCount ,
            Description = string.IsNullOrWhiteSpace(NewTable.Description) ? null : NewTable.Description.Trim() ,
            Floor = SelectedFloor
        };
        SelectedFloor.TableList.Add(table);
        NewTable = new TableVO();
    }

    protected void EditTable(int index)
    {
        if (SelectedFloor is null || index < 0 || index >= SelectedFloor.TableList.Count)
        {
            return;
        }

        var table = SelectedFloor.TableList[index];
        Errors.Clear();
        NewTable = new TableVO
        {
            Name = table.Name ,
            GuestCount = table.GuestCount ,
            Description = table.Description
        };
        EditingTableIndex = index;
    }

    protected void SaveTable()
    {
        if (!IsEditingTable)
        {
            AddTable();
            return;
        }

        Errors.Clear();
        if (SelectedFloor is null || !ValidateTable(NewTable))
        {
            return;
        }

        var table = SelectedFloor.TableList[EditingTableIndex];
        table.Name = NewTable.Name.Trim();
        table.GuestCount = NewTable.GuestCount;
        table.Description = string.IsNullOrWhiteSpace(NewTable.Description) ? null : NewTable.Description.Trim();
        CancelEdit();
    }

    protected void CancelEdit()
    {
        NewTable = new TableVO();
        EditingTableIndex = -1;
        foreach (var key in Errors.Keys.Where(k => k.StartsWith("table-")).ToList())
        {
            Errors.Remove(key);
        }
    }

    protected void RemoveTable(int index)
    {
        if (SelectedFloor is null || index < 0 || index >= SelectedFloor.TableList.Count || index == EditingTableIndex)
        {
            return;
        }

        SelectedFloor.TableList.RemoveAt(index);
        if (IsEditingTable && index < EditingTableIndex)
        {
            EditingTableIndex--;
        }
    }

    private bool ValidateTable(TableVO table)
    {
        var results = new List<ValidationResult>();
        if (!Validator.TryValidateObject(table , new ValidationContext(table) , results , validateAllProperties: true))
        {
            foreach (var result in results)
            {
                var member = result.MemberNames.FirstOrDefault() ?? string.Empty;
                Errors[$"table-{member}"] = result.ErrorMessage ?? "Invalid value.";
            }
        }

        return Errors.Count == 0;
    }
    #endregion

    protected static TimeOnly? ParseTime(object? value) =>
        TimeOnly.TryParse(value?.ToString() , out var time) ? time : null;

    public class FloorFormVO
    {
        [Required, StringLength(100)]
        public string Name { get; set; } = string.Empty;
        [StringLength(500)]
        public string? Description { get; set; }
    }

    private async Task endEdit()
    {
        try
        {
            SubmitErrors.Clear();

            Restaurant = await _fdm.Persist(Restaurant).ShowProcessing(this);
            SubmittedName = Restaurant.Name;
            if (IsNew)
                Submitted = true;
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    private bool ValidateStep(int step)
    {
        Errors.Clear();

        switch (step)
        {
            case 0:
                ValidateMember(Restaurant , nameof(Restaurant.Name));
                ValidateMember(Restaurant , nameof(Restaurant.Description));
                break;
            case 1:
                ValidateMember(Restaurant , nameof(Restaurant.Address));
                ValidateMember(Restaurant , nameof(Restaurant.Phone));
                ValidateMember(Restaurant , nameof(Restaurant.Email));
                break;
            case 2:
                foreach (var hour in Restaurant.OpeningHourList.Where(h => !h.IsClosed))
                {
                    if (hour.OpenTime is null || hour.CloseTime is null || hour.OpenTime >= hour.CloseTime)
                    {
                        Errors[$"hours-{hour.Day}"] = "Opening time must be before closing time.";
                    }
                }
                break;
            case 4:
                //if (Restaurant.FloorList.Count == 0)
                //{
                //    Errors["floor-list"] = "Add at least one floor.";
                //}
                //for (var f = 0 ; f < Restaurant.FloorList.Count ; f++)
                //{
                //    if (Restaurant.FloorList[f].TableList.Count == 0)
                //    {
                //        Errors[$"floor-{f}"] = $"Add at least one table to {Restaurant.FloorList[f].Name}.";
                //    }
                //}
                break;
        }

        return Errors.Count == 0;
    }

    private void ValidateMember(object instance , string member)
    {
        var value = instance.GetType().GetProperty(member)!.GetValue(instance);
        var context = new ValidationContext(instance) { MemberName = member };
        var results = new List<ValidationResult>();

        if (!Validator.TryValidateProperty(value , context , results))
        {
            Errors[member] = results[0].ErrorMessage ?? "Invalid value.";
        }
    }


    protected void ToggleCuisine(CuisineVO cuisine)
    {
        var existing = Restaurant.CuisineList
             .FirstOrDefault(rc => rc.Cuisine?.Id == cuisine.Id);

        if (existing is not null)
        {
            Restaurant.CuisineList.Remove(existing);
        }
        else
        {
            Restaurant.CuisineList.Add(new RestaurantCuisineVO
            {
                Restaurant = Restaurant ,
                Cuisine = cuisine
            });
        }
    }
}