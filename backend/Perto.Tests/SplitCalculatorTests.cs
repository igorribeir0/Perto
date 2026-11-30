using Perto.Api;
using Xunit;
public class SplitCalculatorTests {
 [Fact] public void SplitsWithNoLostCent(){var a=Guid.NewGuid();var b=Guid.NewGuid();var c=Guid.NewGuid();var v=SplitCalculator.Calculate(100m,new[]{a,b,c});Assert.Equal(100m,v.Values.Sum());Assert.Contains(33.34m,v.Values);}
 [Fact] public void RejectsEmptyMembers()=>Assert.Throws<ArgumentException>(()=>SplitCalculator.Calculate(10m,Array.Empty<Guid>()));
 [Fact] public void RejectsDuplicates(){var a=Guid.NewGuid();Assert.Throws<ArgumentException>(()=>SplitCalculator.Calculate(10m,new[]{a,a}));}
}
