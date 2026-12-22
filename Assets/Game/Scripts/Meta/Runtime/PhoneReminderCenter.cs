#if UNITY_IOS || UNITY_ANDROID || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Notifications;
using UnityEngine;

namespace DodgeCounter.Meta
{
    /// <summary>
    /// iPhone and Android through Unity's Mobile Notifications package. Local only: nothing is sent to a server.
    /// Written against the API but never run on a phone.
    /// </summary>
    public sealed class PhoneReminderCenter : IReminderCenter
    {
        private readonly MonoBehaviour runner;

        public PhoneReminderCenter(MonoBehaviour runner)
        {
            this.runner = runner;
            var args = NotificationCenterArgs.Default;
            args.PresentationOptions = NotificationPresentation.Alert | NotificationPresentation.Sound;
            args.AndroidChannelId = "daily";
            args.AndroidChannelName = "Daily reminder";
            args.AndroidChannelDescription = "One reminder a day while the step goal is open.";
            NotificationCenter.Initialize(args);
        }

        public bool Works => true;

        public void Ask(Action<bool> done) => runner.StartCoroutine(WaitForAnswer(done));

        private static IEnumerator WaitForAnswer(Action<bool> done)
        {
            var request = NotificationCenter.RequestPermission();
            while (request.Status == NotificationsPermissionStatus.RequestPending) yield return null;
            done(request.Status == NotificationsPermissionStatus.Granted);
        }

        public void Replace(List<Reminder> reminders)
        {
            NotificationCenter.CancelAllScheduledNotifications();
            for (int i = 0; i < reminders.Count; i++)
                NotificationCenter.ScheduleNotification(new Notification { Identifier = i + 1, Title = reminders[i].title, Text = reminders[i].text },
                    new NotificationDateTimeSchedule(reminders[i].at));
        }

        public void ClearShown() => NotificationCenter.CancelAllDeliveredNotifications();
    }
}
#endif
