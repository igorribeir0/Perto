namespace Perto.Api;
public static class SplitCalculator {
 // Calcula centavos usando divisão inteira para evitar perda de centavos.
 public static Dictionary<Guid,decimal> Calculate(decimal total,IReadOnlyList<Guid> users) {
   if(users.Count==0 || users.Distinct().Count()!=users.Count || total<0) throw new ArgumentException("Participantes/valor inválidos");
   var cents=decimal.ToInt64(decimal.Round(total*100,0,MidpointRounding.AwayFromZero));
   var each=cents/users.Count;var remainder=cents%users.Count;
   return users.Select((id,i)=>new{id,amount=(each+(i<remainder?1:0))/100m}).ToDictionary(x=>x.id,x=>x.amount);
 }
}
