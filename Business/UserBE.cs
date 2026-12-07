using Data.DAO;
using Data.DTO;
using Data.Exceptions;
using Data.Localization;
using Data.Managers;
using Data.VO;
using Data.VO.Customer;
using Data.VO.Restaurant;

namespace Business;

public class UserBE
{
    private UserDAO _dao = new UserDAO();

    public async Task<UserVO> SignInAsync(SignInDTO signIn)
    {
        if (string.IsNullOrWhiteSpace(signIn.Email))
            throw new AppException(ErrorCode.FieldIsRequired, Resources.Email);

        UserVO user = await new UserDAO().GetUserBy(signIn);
        if (user is null)
        {
            signIn.Type = signIn.Type == UserVO.UserType.Owner ? UserVO.UserType.Client : UserVO.UserType.Owner;
            user = await new UserDAO().GetUserBy(signIn);
            if (user is null)
                throw new AppException(ErrorCode.UserNotRegistered);
        }

        if (string.IsNullOrWhiteSpace(signIn.Password))
            throw new AppException(ErrorCode.FieldIsRequired , Resources.Password);
        // Encrypt password once and reuse the value
        string passwordEncrypt = DataEncryptorBE.EncryptString(signIn.Password);

        if (!user.Password.Equals(passwordEncrypt))
            throw new Exception("The password you entered is incorrect. Please re-enter your password.");

        UserSessionManager.LogIn(user, signIn);

        return user;
    }

    public async Task<UserVO> SignUpAsync(SignUpDTO signUp)
    {
        await Validation(signUp);
        UserVO user = CreateUserBy(signUp);
        // TODO: Replace stub with real account creation.
        return await _dao.Merge(user);
    }

    private UserVO CreateUserBy(SignUpDTO signUp)
    {
        UserVO user = GetNew();

        user.Name = signUp.FullName;
        user.Email = signUp.Email;
        user.Phone = signUp.Phone;
        user.Password = DataEncryptorBE.EncryptString(signUp.Password);
        user.Type = signUp.Type;

        switch (user.Type)
        {
            case UserVO.UserType.Owner:
            {
                user.Owner = new RestaurantOwnerVO();
                user.Owner.Name = signUp.FullName;
                user.Owner.Email = signUp.Email;
                user.Owner.Phone = signUp.Phone;
            }
            break;
            case UserVO.UserType.Client:
            {
                user.Customer = new CustomerVO();
                user.Customer.Name = signUp.FullName;
                user.Customer.Email = signUp.Email;
                user.Customer.Phone = signUp.Phone;
            }
            break;
            case UserVO.UserType.Management:
                throw new Exception("Management accounts cannot be created through sign-up.");
        }

        return user;
    }

    private UserVO GetNew()
    {
        UserVO user = new UserVO();

        return user;
    }

    private async Task Validation(SignUpDTO signUp)
    {
        if (string.IsNullOrWhiteSpace(signUp.FullName))
            throw new AppException(ErrorCode.FieldIsRequired , Resources.Name);

        if (string.IsNullOrWhiteSpace(signUp.Email))
            throw new AppException(ErrorCode.FieldIsRequired , nameof(signUp.Email));

        if (string.IsNullOrWhiteSpace(signUp.Password))
            throw new AppException(ErrorCode.FieldIsRequired , nameof(signUp.Password));

        if (string.IsNullOrWhiteSpace(signUp.ConfirmPassword))
            throw new AppException(ErrorCode.FieldIsRequired , nameof(signUp.ConfirmPassword));

        if (signUp.Password != signUp.ConfirmPassword)
            throw new AppException(ErrorCode.InvalidUser);

        if (signUp.Type == UserVO.UserType.Management)
            throw new AppException(ErrorCode.AccessDenied);

        if (await _dao.IsUserExist(signUp))
            throw new AppException(ErrorCode.EmailAlreadyExists, signUp.Email);
    }
}
