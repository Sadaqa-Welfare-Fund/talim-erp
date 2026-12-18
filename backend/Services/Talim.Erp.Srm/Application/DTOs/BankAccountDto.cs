namespace Talim.Erp.Srm.Application.DTOs;

public sealed record BankAccountDto(
  string AccountNo,
  string AccountName,
  string BankName,
  string? Branch,
  string? Address,
  string? SwiftCode,
  string? Iban,
  string Currency,
  bool IsOfficial);
