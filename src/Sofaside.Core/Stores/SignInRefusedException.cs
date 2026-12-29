namespace Sofaside.Core.Stores;

/// <summary>The store no longer accepts the sign-in. Only the user can solve that, by signing in again.</summary>
public sealed class SignInRefusedException(string message) : Exception(message);
