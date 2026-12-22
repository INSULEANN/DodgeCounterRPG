// The iPhone's own step history (Core Motion). It counts with the screen off or the game closed and keeps seven days.
// Used by IosPedometerSource.cs.
#import <CoreMotion/CoreMotion.h>

typedef void (*RuneStepsCallback)(int request, int ok, int steps, double meters);

static CMPedometer* RunePedometer()
{
    static CMPedometer* pedometer = nil;
    if (pedometer == nil) pedometer = [[CMPedometer alloc] init];
    return pedometer;
}

extern "C" int RunePedometerAvailable()
{
    return [CMPedometer isStepCountingAvailable] ? 1 : 0;
}

/// 0 not asked yet, 1 restricted, 2 denied, 3 allowed
extern "C" int RunePedometerAuthorization()
{
    return (int)[CMPedometer authorizationStatus];
}

/// The first call makes iOS ask the player for permission. Times are Unix seconds.
extern "C" void RunePedometerQuery(int request, double from, double to, RuneStepsCallback callback)
{
    [RunePedometer() queryPedometerDataFromDate:[NSDate dateWithTimeIntervalSince1970:from]
                                         toDate:[NSDate dateWithTimeIntervalSince1970:to]
                                    withHandler:^(CMPedometerData* data, NSError* error)
    {
        int ok = error == nil && data != nil ? 1 : 0;
        int steps = ok ? [data.numberOfSteps intValue] : 0;
        double meters = ok && data.distance != nil ? [data.distance doubleValue] : -1;
        // Unity runs on the main thread; Core Motion answers on another one.
        dispatch_async(dispatch_get_main_queue(), ^{ callback(request, ok, steps, meters); });
    }];
}
