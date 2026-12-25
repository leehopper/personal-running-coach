# Distance, time and pace

Use the unit in the field name. Different boundaries use different scales.

| Value | Representation |
| --- | --- |
| Distance | `Distance` stores meters. One mile is 1,609.344 meters. |
| Duration | `Duration` stores .NET ticks and exposes seconds and minutes. |
| Pace | `Pace` stores seconds per kilometer. A smaller value is faster. |
| Training history | `WorkoutSummary` uses kilometers, minutes and time per kilometer. |
| Display | `PreferredUnits` selects kilometers or miles. A missing settings row defaults to kilometers. |

The runner can change the display preference in Settings. The form saves it separately from the onboarding answers. The API keeps training targets in their original units when the display changes.

For a five-mile run, the log form sends 8,046.72 meters. A chat draft keeps the value 5 and the stated unit. On confirmation the API converts it to the same distance. This keeps unit arithmetic in code. Convert once at the input boundary and round only for display.

For a new distance or pace field, check the DTO, the stored value, the coaching context and both display modes. Test the round trip and the missing-preference case. A calendar date such as a workout day must also survive a browser time-zone change.
