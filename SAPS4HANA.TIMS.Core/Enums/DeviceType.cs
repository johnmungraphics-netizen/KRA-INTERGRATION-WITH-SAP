using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

// SAPS4HANA.TIMS.Core/Enums/DeviceType.cs
namespace SAPS4HANA.TIMS.Core.Enums
{
    public enum DeviceType
    {
        DTR = 1,
        Pergamon = 2,
        Tremol = 3,
        NEXGO = 4,
        Tevin = 5,
        Novitus = 6,
        DateCS = 7
    }

    public enum DeviceCommandType
    {
        Invoice = 1,        // @1j
        CreditNote = 3,     // @3j
        CustomerPIN = 39,   // @39F
        HSCode = 72,        // H
        Price = 80,         // P
        Discount = 77,      // M
        Total = 84,         // T
        Submit = 83,        // S
        Finalize = 74       // J
    }
}
